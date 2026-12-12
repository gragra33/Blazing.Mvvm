using System.ComponentModel;
using System.Runtime.ExceptionServices;
using Blazing.Mvvm.ComponentModel;
using Blazing.Mvvm.Components.TwoWayBinding;
using Microsoft.AspNetCore.Components;

namespace Blazing.Mvvm.Components;

/// <summary>
/// A base class for Blazor components that create a service provider scope and resolve a ViewModel of type <typeparamref name="TViewModel"/>.
/// </summary>
/// <typeparam name="TViewModel">The type of the ViewModel associated with this component. Must implement <see cref="IViewModelBase"/>.</typeparam>
/// <remarks>
/// Use <see cref="MvvmOwningComponentBase{TViewModel}" /> as a base class to author components that control
/// the lifetime of a ViewModel and a service provider scope. This is useful when using a transient or scoped service that
/// requires disposal, such as a repository or database abstraction. Using <see cref="MvvmOwningComponentBase{TViewModel}" />
/// ensures that the ViewModel and related services sharing its scope are disposed with the component.
/// </remarks>
public abstract class MvvmOwningComponentBase<TViewModel> : OwningComponentBase, IView<TViewModel>, IAsyncDisposable
    where TViewModel : IViewModelBase
{
    private TViewModel? _viewModel;

    /// <summary>
    /// The ViewModel whose <see cref="INotifyPropertyChanged.PropertyChanged"/> event this component subscribed to.
    /// </summary>
    private IViewModelBase? _subscribedViewModel;

    /// <summary>
    /// Helper for automatic two-way binding between View parameters and ViewModel properties.
    /// </summary>
    private TwoWayBindingHelper<TViewModel>? _bindingHelper;

    /// <summary>
    /// Whether asynchronous disposal has started. The service scope, and with it the ViewModel, is disposed in
    /// <see cref="DisposeAsyncCore"/>, before <see cref="OwningComponentBase.IsDisposed"/> becomes <see langword="true"/>.
    /// </summary>
    private bool _isReleasing;

    /// <summary>
    /// Gets a value indicating whether disposal has started, after which lifecycle calls are no longer forwarded to the ViewModel.
    /// </summary>
    private bool IsReleased => IsDisposed || _isReleasing;

    /// <summary>
    /// Gets or sets the parameter resolver used to set parameters on the View and ViewModel.
    /// </summary>
    [Inject]
    protected IParameterResolver ParameterResolver { get; set; } = null!;

    /// <summary>
    /// Gets or sets the <c>ViewModel</c> associated with this component, resolved from the <see cref="OwningComponentBase.ScopedServices"/>.
    /// </summary>
    protected virtual TViewModel ViewModel
    {
        get => _viewModel ??= ViewModelResolver.Resolve(this, ScopedServices);
        set => _viewModel = value;
    }

    /// <summary>
    /// Disposes the component asynchronously and releases unmanaged resources.
    /// </summary>
    /// <remarks>
    /// A call made after disposal has started or finished returns without doing anything and without waiting for the earlier
    /// call to complete. Disposal has started once this method has been called, or once <see cref="IDisposable.Dispose"/>
    /// has reached the base class.
    /// <para>
    /// The View first releases its subscriptions to the ViewModel, then awaits <see cref="DisposeAsyncCore"/>, which disposes
    /// the service scope and with it the ViewModel, then runs the synchronous disposal path through <see cref="IDisposable"/>.
    /// Every step runs even when an earlier one throws; a single failure is rethrown as it is, and several are reported
    /// together in an <see cref="AggregateException"/>.
    /// </para>
    /// </remarks>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous dispose operation.</returns>
    public async ValueTask DisposeAsync()
    {
        if (IsReleased)
        {
            return;
        }

        _isReleasing = true;
        List<Exception>? exceptions = null;

        // A ViewModel that raises PropertyChanged while the scope disposes it must no longer reach the View or its parent
        try
        {
            ReleaseViewModelSubscriptions();
        }
        catch (Exception exception)
        {
            (exceptions ??= []).Add(exception);
        }

        try
        {
            await DisposeAsyncCore();
        }
        catch (Exception exception)
        {
            (exceptions ??= []).Add(exception);
        }

        try
        {
            ((IDisposable)this).Dispose();
        }
        catch (Exception exception)
        {
            (exceptions ??= []).Add(exception);
        }

        GC.SuppressFinalize(this);

        if (exceptions is [var singleException])
        {
            ExceptionDispatchInfo.Throw(singleException);
        }

        if (exceptions is not null)
        {
            throw new AggregateException(exceptions);
        }
    }

    /// <summary>
    /// Invoked after the component has rendered.
    /// </summary>
    /// <remarks>
    /// Not forwarded once disposal has started, which happens when the ViewModel's own after-render work causes the
    /// component to be removed.
    /// </remarks>
    /// <param name="firstRender">True if this is the first time <see cref="OnAfterRender(bool)"/> is called; otherwise, false.</param>
    protected override void OnAfterRender(bool firstRender)
    {
        if (!IsReleased)
        {
            ViewModel.OnAfterRender(firstRender);
        }
    }

    /// <summary>
    /// Asynchronously invoked after the component has rendered.
    /// </summary>
    /// <remarks>
    /// Not forwarded once disposal has started, which happens when <see cref="OnAfterRender(bool)"/> causes the component
    /// to be removed.
    /// </remarks>
    /// <param name="firstRender">True if this is the first time <see cref="OnAfterRenderAsync(bool)"/> is called; otherwise, false.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    protected override Task OnAfterRenderAsync(bool firstRender)
        => IsReleased ? Task.CompletedTask : ViewModel.OnAfterRenderAsync(firstRender);

    /// <summary>
    /// Initializes the component and subscribes to ViewModel property changes.
    /// </summary>
    protected override void OnInitialized()
    {
        _subscribedViewModel = ViewModel;
        _subscribedViewModel.PropertyChanged += OnPropertyChanged;
        ViewModelViews.Add(_subscribedViewModel);
        ViewModel.OnInitialized();

        // Automatically initialize two-way binding helper
        // It will detect and wire up EventCallback<T> parameters that follow the {PropertyName}Changed convention
        _bindingHelper = new TwoWayBindingHelper<TViewModel>(this, ViewModel, DispatchToRendererAsync);
        _bindingHelper.Initialize();
    }

    /// <summary>
    /// Asynchronously initializes the component.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    protected override Task OnInitializedAsync()
        => ViewModel.OnInitializedAsync();

    /// <summary>
    /// Sets parameters on the component and ViewModel.
    /// </summary>
    /// <remarks>
    /// Not forwarded once disposal has started, which happens when the component is removed while
    /// <see cref="OnInitializedAsync"/> is still running.
    /// </remarks>
    protected override void OnParametersSet()
    {
        if (!IsReleased)
        {
            ViewModel.OnParametersSet();
        }
    }

    /// <summary>
    /// Asynchronously sets parameters on the component and ViewModel.
    /// </summary>
    /// <remarks>
    /// Not forwarded once disposal has started, which happens when the component is removed while
    /// <see cref="OnInitializedAsync"/> is still running.
    /// </remarks>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    protected override Task OnParametersSetAsync()
        => IsReleased ? Task.CompletedTask : ViewModel.OnParametersSetAsync();

    /// <summary>
    /// Sets parameters from the given <see cref="ParameterView"/> on both the View and its ViewModel using the <see cref="ParameterResolver"/>.
    /// </summary>
    /// <remarks>
    /// Once disposal has started no parameters are set, on the View or on the ViewModel.
    /// </remarks>
    /// <param name="parameters">The parameters to set.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (IsReleased)
        {
            return base.SetParametersAsync(ParameterView.Empty);
        }

        return ParameterResolver.SetParameters(this, ViewModel, parameters)
            ? base.SetParametersAsync(ParameterView.Empty)
            : base.SetParametersAsync(parameters);
    }

    /// <summary>
    /// Determines whether the component should render.
    /// </summary>
    /// <remarks>
    /// Returns <see langword="false"/> without asking the ViewModel once disposal has started.
    /// </remarks>
    /// <returns><c>true</c> if the component should render; otherwise, <c>false</c>.</returns>
    protected override bool ShouldRender()
        => !IsReleased && ViewModel.ShouldRender();

    /// <summary>
    /// Disposes the component and releases unmanaged resources.
    /// </summary>
    /// <remarks>
    /// The service scope is disposed even when the release of the View's subscriptions throws. When one of the two steps
    /// throws, this method rethrows that exception. When both steps throw, this method throws an
    /// <see cref="AggregateException"/> that holds the two exceptions, in that order.
    /// </remarks>
    /// <param name="disposing">True if called from the public Dispose method; false if called from a finalizer.</param>
    protected override void Dispose(bool disposing)
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            if (disposing)
            {
                ReleaseViewModelSubscriptions();
            }
        }
        catch (Exception releaseException)
        {
            try
            {
                base.Dispose(disposing);
            }
            catch (Exception scopeException)
            {
                throw new AggregateException(releaseException, scopeException);
            }

            throw;
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Disposes the service scope asynchronously, if the component created one.
    /// </summary>
    /// <remarks>
    /// Override to add asynchronous cleanup, and call the base implementation. This runs after the View has released its
    /// subscriptions to the ViewModel, and before <see cref="Dispose(bool)"/>.
    /// </remarks>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous dispose operation.</returns>
    protected override ValueTask DisposeAsyncCore()
        => base.DisposeAsyncCore();

    /// <summary>
    /// Releases the View's subscriptions to the ViewModel it subscribed to: the property change handler, the View's claim on a
    /// recipient ViewModel (see <see cref="ViewModelViews"/>) and the two-way binding helper. A second call does nothing.
    /// </summary>
    /// <remarks>
    /// The View never resolves a ViewModel here, because the scope can already be disposed. The binding helper is released
    /// even when the ViewModel's deactivation throws.
    /// </remarks>
    private void ReleaseViewModelSubscriptions()
    {
        try
        {
            if (_subscribedViewModel is { } subscribedViewModel)
            {
                // Clear the field first, so that a second call cannot release the View's claim twice
                _subscribedViewModel = null;
                subscribedViewModel.PropertyChanged -= OnPropertyChanged;
                ViewModelViews.Remove(subscribedViewModel);
            }
        }
        finally
        {
            _bindingHelper?.Dispose();
            _bindingHelper = null;
        }
    }

    /// <summary>
    /// Runs two-way binding work on the renderer's dispatcher, and passes an exception to the renderer.
    /// </summary>
    /// <param name="work">The work to run.</param>
    /// <returns>A <see cref="Task"/> that completes when the work has run.</returns>
    private Task DispatchToRendererAsync(Func<Task> work)
        => InvokeAsync(async () =>
        {
            try
            {
                await work();
            }
            catch (Exception exception)
            {
                await DispatchExceptionAsync(exception);
            }
        });

    /// <summary>
    /// Handles property change notifications from the ViewModel and triggers a UI update.
    /// </summary>
    /// <param name="o">The sender object.</param>
    /// <param name="propertyChangedEventArgs">The event data.</param>
    private void OnPropertyChanged(object? o, PropertyChangedEventArgs propertyChangedEventArgs)
        => InvokeAsync(StateHasChanged);
}
