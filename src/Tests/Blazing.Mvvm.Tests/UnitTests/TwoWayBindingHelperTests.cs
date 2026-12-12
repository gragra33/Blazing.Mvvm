using Blazing.Mvvm.ComponentModel;
using Blazing.Mvvm.Components.TwoWayBinding;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.AspNetCore.Components;

namespace Blazing.Mvvm.Tests.UnitTests;

/// <summary>
/// Unit tests for the public constructor of <see cref="TwoWayBindingHelper{TViewModel}"/>, which runs each callback on the
/// thread that raises the change and ignores its exceptions.
/// </summary>
public partial class TwoWayBindingHelperTests
{
    /// <summary>
    /// Tests that a change raised on another thread invokes the callback inline, on that thread.
    /// </summary>
    [Fact]
    public void GivenPublicConstructor_WhenViewModelChangesOnAnotherThread_ThenCallbackRunsInlineOnThatThread()
    {
        // Arrange
        var viewModel = new BindingViewModel();
        var callbackThreadIds = new List<int>();
        var component = new BindingComponent(EventCallback.Factory.Create<int>(new object(), _ => callbackThreadIds.Add(Environment.CurrentManagedThreadId)));
        using var sut = new TwoWayBindingHelper<BindingViewModel>(component, viewModel);
        sut.Initialize();
        var raisingThreadId = 0;
        var callbackCountAfterChange = 0;
        var raisingThread = new Thread(() =>
        {
            raisingThreadId = Environment.CurrentManagedThreadId;
            viewModel.Counter = 7;
            callbackCountAfterChange = callbackThreadIds.Count;
        });

        // Act
        raisingThread.Start();
        raisingThread.Join();

        // Assert
        callbackCountAfterChange.ShouldBe(1);
        callbackThreadIds.ShouldBe([raisingThreadId]);
    }

    /// <summary>
    /// Tests that a callback that throws does not throw to the code that changes the ViewModel, and does not stop later callbacks.
    /// </summary>
    [Fact]
    public void GivenPublicConstructor_WhenCallbackThrows_ThenRaiserUnaffectedAndLaterCallbacksRun()
    {
        // Arrange
        var viewModel = new BindingViewModel();
        var receivedValues = new List<int>();
        var component = new BindingComponent(EventCallback.Factory.Create<int>(new object(), value =>
        {
            receivedValues.Add(value);
            if (receivedValues.Count == 1)
            {
                throw new InvalidOperationException("Callback failed");
            }
        }));
        using var sut = new TwoWayBindingHelper<BindingViewModel>(component, viewModel);
        sut.Initialize();

        // Act
        var firstChange = () => viewModel.Counter = 1;
        firstChange.ShouldNotThrow();
        viewModel.Counter = 2;

        // Assert
        receivedValues.ShouldBe([1, 2]);
    }

    /// <summary>
    /// A ViewModel with one two-way bound View parameter.
    /// </summary>
    public sealed partial class BindingViewModel : ViewModelBase
    {
        [ObservableProperty]
        [property: ViewParameter]
        private int _counter;
    }

    /// <summary>
    /// A component with a two-way bound <c>Counter</c> parameter. The tests do not render it, so the constructor sets the callback.
    /// </summary>
    /// <param name="counterChanged">The callback for changes of the bound value.</param>
    public sealed class BindingComponent(EventCallback<int> counterChanged) : ComponentBase
    {
        /// <summary>
        /// Gets or sets the bound value.
        /// </summary>
        [Parameter]
        public int Counter { get; set; }

        /// <summary>
        /// Gets or sets the callback for changes of the bound value.
        /// </summary>
        [Parameter]
        public EventCallback<int> CounterChanged { get; set; } = counterChanged;
    }
}