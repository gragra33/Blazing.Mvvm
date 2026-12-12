using System.ComponentModel;
using System.Reflection;
using Blazing.Mvvm.ComponentModel;
using Microsoft.AspNetCore.Components;

namespace Blazing.Mvvm.Components.TwoWayBinding;

/// <summary>
/// Provides automatic two-way binding between View component parameters and ViewModel properties
/// that are marked with the <see cref="ViewParameterAttribute"/>.
/// </summary>
/// <typeparam name="TViewModel">The type of the ViewModel. Must implement <see cref="IViewModelBase"/>.</typeparam>
/// <remarks>
/// This helper automatically detects EventCallback&lt;T&gt; parameters that follow the Blazor naming convention
/// (e.g., {PropertyName}Changed) and wires them up to the corresponding ViewModel property changes.
/// It handles proper subscription and disposal to prevent memory leaks.
/// </remarks>
public sealed class TwoWayBindingHelper<TViewModel> : IDisposable
    where TViewModel : IViewModelBase
{
    private readonly TViewModel _viewModel;
    private readonly ComponentBase _component;
    private readonly Func<Func<Task>, Task> _invokeAsync;
    private readonly Func<Exception, Task> _dispatchException;
    private readonly Dictionary<string, EventCallbackInfo> _eventCallbacks = new();

    /// <summary>
    /// The names of the bound properties, which <see cref="Initialize"/> sets once, so that another thread can read them.
    /// </summary>
    private IReadOnlySet<string> _boundPropertyNames = new HashSet<string>();
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="TwoWayBindingHelper{TViewModel}"/> class.
    /// </summary>
    /// <remarks>
    /// The helper invokes a callback on the thread that raises the ViewModel's property change, and ignores an exception
    /// from the callback.
    /// </remarks>
    /// <param name="component">The component that owns this helper.</param>
    /// <param name="viewModel">The ViewModel to bind to.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="component"/> or <paramref name="viewModel"/> is null.</exception>
    public TwoWayBindingHelper(ComponentBase component, TViewModel viewModel)
        : this(component, viewModel, work => work(), _ => Task.CompletedTask)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TwoWayBindingHelper{TViewModel}"/> class that runs each callback through
    /// <paramref name="invokeAsync"/>, such as the component's renderer dispatcher, and gives an exception from a callback to
    /// <paramref name="dispatchException"/>.
    /// </summary>
    /// <param name="component">The component that owns this helper.</param>
    /// <param name="viewModel">The ViewModel to bind to.</param>
    /// <param name="invokeAsync">Runs the work that compares the values and invokes a callback.</param>
    /// <param name="dispatchException">Receives an exception from the work, such as the renderer's exception handling.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    internal TwoWayBindingHelper(
        ComponentBase component,
        TViewModel viewModel,
        Func<Func<Task>, Task> invokeAsync,
        Func<Exception, Task> dispatchException)
    {
        _component = component ?? throw new ArgumentNullException(nameof(component));
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _invokeAsync = invokeAsync ?? throw new ArgumentNullException(nameof(invokeAsync));
        _dispatchException = dispatchException ?? throw new ArgumentNullException(nameof(dispatchException));
    }

    /// <summary>
    /// Initializes the two-way binding by scanning for EventCallback parameters and subscribing to ViewModel property changes.
    /// </summary>
    /// <remarks>
    /// This method should be called during the component's OnInitialized lifecycle method.
    /// It scans the component for EventCallback&lt;T&gt; properties that match the {PropertyName}Changed pattern
    /// and sets up automatic invocation when the corresponding ViewModel property changes.
    /// </remarks>
    public void Initialize()
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(TwoWayBindingHelper<TViewModel>));

        // Scan component for EventCallback<T> properties
        var componentType = _component.GetType();
        var properties = componentType.GetProperties(BindingFlags.Public | BindingFlags.Instance);

        foreach (var property in properties)
        {
            // Check if property is an EventCallback<T>
            if (!property.PropertyType.IsGenericType)
                continue;

            var genericType = property.PropertyType.GetGenericTypeDefinition();
            if (genericType != typeof(EventCallback<>))
                continue;

            // Check if it follows the {PropertyName}Changed naming convention
            if (!property.Name.EndsWith("Changed"))
                continue;

            var propertyName = property.Name[..^7]; // Remove "Changed" suffix
            var valueType = property.PropertyType.GetGenericArguments()[0];

            // Check if corresponding ViewModel property exists and has [ViewParameter]
            var viewModelProperty = _viewModel.GetType().GetProperty(propertyName);
            if (viewModelProperty == null)
                continue;

            var hasViewParameter = viewModelProperty.GetCustomAttribute<ViewParameterAttribute>() != null;
            if (!hasViewParameter)
                continue;

            // Store the EventCallback info
            var eventCallback = property.GetValue(_component);
            if (eventCallback != null)
            {
                _eventCallbacks[propertyName] = new EventCallbackInfo(
                    propertyName,
                    eventCallback,
                    valueType,
                    property.PropertyType
                );
            }
        }

        // Subscribe to ViewModel property changes
        if (_eventCallbacks.Count > 0)
        {
            _boundPropertyNames = new HashSet<string>(_eventCallbacks.Keys);
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    /// <summary>
    /// Handles property change notifications from the ViewModel and dispatches the invocation of the corresponding EventCallback.
    /// </summary>
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || !_boundPropertyNames.Contains(e.PropertyName))
            return;

        // The values are read in the dispatched work, so nothing is read on the thread that raised the change
        var propertyName = e.PropertyName;
        _ = _invokeAsync(async () =>
        {
            try
            {
                await InvokeEventCallbackIfChangedAsync(propertyName);
            }
            catch (Exception exception)
            {
                await _dispatchException(exception);
            }
        });
    }

    /// <summary>
    /// Invokes the EventCallback of a property when the ViewModel's value differs from the component's parameter value.
    /// </summary>
    private async Task InvokeEventCallbackIfChangedAsync(string propertyName)
    {
        if (_isDisposed || !_eventCallbacks.TryGetValue(propertyName, out var callbackInfo))
            return;

        // Get the current value from the ViewModel
        var viewModelProperty = _viewModel.GetType().GetProperty(propertyName);
        if (viewModelProperty == null)
            return;

        var currentValue = viewModelProperty.GetValue(_viewModel);

        // Get the corresponding component parameter value to check if it's different
        var componentProperty = _component.GetType().GetProperty(propertyName);
        if (componentProperty != null)
        {
            var componentValue = componentProperty.GetValue(_component);

            // Only invoke if the values are different
            if (Equals(currentValue, componentValue))
                return;
        }

        // Use reflection to call InvokeAsync on the EventCallback<T>, without wrapping an exception from the callback
        var invokeMethod = callbackInfo.EventCallbackType.GetMethod("InvokeAsync", [callbackInfo.ValueType]);
        if (invokeMethod?.Invoke(callbackInfo.EventCallback, BindingFlags.DoNotWrapExceptions, null, [currentValue], null) is Task task)
        {
            await task;
        }
    }


    /// <summary>
    /// Releases all resources used by the <see cref="TwoWayBindingHelper{TViewModel}"/>.
    /// </summary>
    /// <remarks>
    /// This method unsubscribes from all ViewModel property change events to prevent memory leaks.
    /// It should be called during the component's Dispose method.
    /// </remarks>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _eventCallbacks.Clear();
        _isDisposed = true;
    }

    /// <summary>
    /// Holds information about an EventCallback that should be invoked when a property changes.
    /// </summary>
    private sealed class EventCallbackInfo(
        string propertyName,
        object eventCallback,
        Type valueType,
        Type eventCallbackType)
    {
        public string PropertyName { get; } = propertyName;
        public object EventCallback { get; } = eventCallback;
        public Type ValueType { get; } = valueType;
        public Type EventCallbackType { get; } = eventCallbackType;
    }
}
