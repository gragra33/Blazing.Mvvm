using System.Reflection;
using Blazing.Mvvm.ComponentModel;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.Tests.Infrastructure.Fakes;
using Bunit;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace Blazing.Mvvm.Tests.ComponentTests;

/// <summary>
/// Component tests verifying how the three base classes release the ViewModel a View subscribed to.
/// </summary>
public partial class ViewModelReleaseTests : BunitContext
{
    /// <summary>
    /// Tests that an owning View whose asynchronous and synchronous cleanup both throw reports both failures.
    /// </summary>
    [Fact]
    public async Task GivenCoreAndDisposeBothThrowing_WhenOwningViewDisposedAsync_ThenBothFailuresReported()
    {
        // Arrange
        AddMvvm();
        Services.AddScoped<IDisposalTrackingViewModel, DisposalTrackingViewModel>();
        var view = Render<ThrowingCleanupOwningView>().Instance;
        view.IsCoreThrowing = true;
        view.IsDisposeThrowing = true;

        // Act
        var exception = await Should.ThrowAsync<AggregateException>(view.DisposeAsync().AsTask());

        // Assert
        exception.InnerExceptions.Count.ShouldBe(2);
        exception.InnerExceptions[0].ShouldBeSameAs(view.CoreFailure);
        exception.InnerExceptions[1].ShouldBeSameAs(view.DisposeFailure);
    }

    /// <summary>
    /// Tests that an owning View rethrows a single cleanup failure as it is.
    /// </summary>
    /// <param name="isCoreThrowing">Whether the asynchronous cleanup throws rather than the synchronous one.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GivenOneCleanupThrowing_WhenOwningViewDisposedAsync_ThenFailureRethrownUnwrapped(bool isCoreThrowing)
    {
        // Arrange
        AddMvvm();
        Services.AddScoped<IDisposalTrackingViewModel, DisposalTrackingViewModel>();
        var view = Render<ThrowingCleanupOwningView>().Instance;
        view.IsCoreThrowing = isCoreThrowing;
        view.IsDisposeThrowing = !isCoreThrowing;

        // Act
        var exception = await Should.ThrowAsync<Exception>(view.DisposeAsync().AsTask());

        // Assert
        exception.ShouldBeSameAs(isCoreThrowing ? view.CoreFailure : view.DisposeFailure);
    }

    /// <summary>
    /// Tests that an owning View whose release of subscriptions and scope disposal both throw on a direct <c>Dispose</c>
    /// reports both failures, and still disposes the scope.
    /// </summary>
    [Fact]
    public void GivenReleaseAndScopeBothThrowing_WhenOwningViewDisposed_ThenBothFailuresReported()
    {
        // Arrange
        var failures = AddThrowingReleaseServices(isReleaseThrowing: true, isScopeThrowing: true);
        var view = Render<ThrowingReleaseOwningView>().Instance;

        // Act
        var exception = Should.Throw<AggregateException>(() => ((IDisposable)view).Dispose());

        // Assert
        exception.InnerExceptions.Count.ShouldBe(2);
        exception.InnerExceptions[0].ShouldBeSameAs(failures.ReleaseFailure);
        exception.InnerExceptions[1].ShouldBeSameAs(failures.ScopeFailure);
        failures.IsScopeDisposed.ShouldBeTrue();
    }

    /// <summary>
    /// Tests that an owning View whose release of subscriptions and <c>DisposeAsyncCore</c> both throw reports both failures.
    /// </summary>
    [Fact]
    public async Task GivenReleaseAndCoreBothThrowing_WhenOwningViewDisposedAsync_ThenBothFailuresReported()
    {
        // Arrange
        var failures = AddThrowingReleaseServices(isReleaseThrowing: true, isScopeThrowing: false);
        failures.IsCoreThrowing = true;
        var view = Render<ThrowingReleaseOwningView>().Instance;

        // Act
        var exception = await Should.ThrowAsync<AggregateException>(view.DisposeAsync().AsTask());

        // Assert
        exception.InnerExceptions.Count.ShouldBe(2);
        exception.InnerExceptions[0].ShouldBeSameAs(failures.ReleaseFailure);
        exception.InnerExceptions[1].ShouldBeSameAs(failures.CoreFailure);
    }

    /// <summary>
    /// Tests that an owning View rethrows a single failure of a direct <c>Dispose</c> as it is.
    /// </summary>
    /// <param name="isReleaseThrowing">Whether the release of subscriptions throws rather than the scope disposal.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GivenReleaseOrScopeThrowing_WhenOwningViewDisposed_ThenFailureRethrownUnwrapped(bool isReleaseThrowing)
    {
        // Arrange
        var failures = AddThrowingReleaseServices(isReleaseThrowing, isScopeThrowing: !isReleaseThrowing);
        var view = Render<ThrowingReleaseOwningView>().Instance;

        // Act
        var exception = Should.Throw<Exception>(() => ((IDisposable)view).Dispose());

        // Assert
        exception.ShouldBeSameAs(isReleaseThrowing ? failures.ReleaseFailure : failures.ScopeFailure);
        failures.IsScopeDisposed.ShouldBeTrue();
    }

    /// <summary>
    /// Tests that disposing an owning View that was never initialized resolves no ViewModel.
    /// </summary>
    /// <param name="isAsync">Whether the View is disposed asynchronously.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GivenOwningViewNeverInitialized_WhenDisposed_ThenNoViewModelResolved(bool isAsync)
    {
        // Arrange
        AddMvvm();
        var counter = new DisposalTrackingCreationCounter();
        Services.AddSingleton(counter);
        Services.AddScoped<IDisposalTrackingViewModel, CountedDisposalTrackingViewModel>();
        var view = new ThrowingCleanupOwningView();
        typeof(OwningComponentBase).GetProperty("ScopeFactory", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(view, Services.GetRequiredService<IServiceScopeFactory>());

        // Act
        if (isAsync)
        {
            await view.DisposeAsync();
        }
        else
        {
            ((IDisposable)view).Dispose();
        }

        // Assert
        counter.Count.ShouldBe(0);
    }

    /// <summary>
    /// Tests that a ViewModel that raises <c>PropertyChanged</c> while its scope disposes it no longer reaches the owning View.
    /// </summary>
    [Fact]
    public async Task GivenViewModelNotifyingOnDispose_WhenOwningViewDisposedAsync_ThenParentCallbackNotInvoked()
    {
        // Arrange
        AddMvvm();
        Services.AddScoped<NotifyingOnDisposeViewModel>();
        var host = Render<BindingHost>(parameters => parameters.Add(host => host.ChildType, typeof(NotifyingOnDisposeOwningView)));
        var view = host.FindComponent<NotifyingOnDisposeOwningView>().Instance;

        // Act
        await view.DisposeAsync();

        // Assert
        host.Instance.CallbackCount.ShouldBe(0);
    }

    /// <summary>
    /// Tests that a disposed owning View no longer asks to render when the ViewModel it subscribed to changes, also after the View swapped its ViewModel.
    /// </summary>
    /// <param name="isSwapped">Whether the View replaces its ViewModel before it is disposed.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GivenOwningViewDisposed_WhenSubscribedViewModelChanges_ThenViewDoesNotAskToRender(bool isSwapped)
    {
        // Arrange
        AddMvvm();
        Services.AddScoped<BindingViewModel>();
        var view = Render<RenderRequestCountingOwningView>().Instance;
        var original = view.CurrentViewModel;
        var initialRequestCount = view.RenderRequestCount;
        await Renderer.Dispatcher.InvokeAsync(() => original.Counter = 1);
        view.RenderRequestCount.ShouldBeGreaterThan(initialRequestCount);
        if (isSwapped)
        {
            view.AssignViewModel(new BindingViewModel());
        }

        await view.DisposeAsync();
        var requestCount = view.RenderRequestCount;

        // Act
        await Renderer.Dispatcher.InvokeAsync(() => original.Counter = 5);

        // Assert
        view.RenderRequestCount.ShouldBe(requestCount);
    }

    /// <summary>
    /// Tests that an owning View that swapped its ViewModel releases the ViewModel it subscribed to, not the one it holds.
    /// </summary>
    [Fact]
    public async Task GivenViewModelReplacedThroughSetter_WhenOwningViewDisposed_ThenOriginalDeactivated()
    {
        // Arrange
        AddMvvm();
        Services.AddSingleton<IMessenger>(new StrongReferenceMessenger());
        Services.AddScoped<SharedRecipientViewModel>();
        var view = Render<RecipientOwningView>().Instance;
        var original = view.CurrentViewModel;
        var replacement = new SharedRecipientViewModel(new StrongReferenceMessenger());
        replacement.OnInitialized();
        view.AssignViewModel(replacement);

        // Act
        await DisposeComponentsAsync();

        // Assert
        original.IsActive.ShouldBeFalse();
        replacement.IsActive.ShouldBeTrue();
    }

    /// <summary>
    /// Tests that a recipient ViewModel shared by two Views stays active until the last of them is removed, and that a new View activates it again.
    /// </summary>
    /// <param name="firstType">The type of the first View.</param>
    /// <param name="secondType">The type of the second View.</param>
    [Theory]
    [InlineData(typeof(RecipientLayout), typeof(RecipientView))]
    [InlineData(typeof(RecipientView), typeof(RecipientLayout))]
    [InlineData(typeof(RecipientOwningView), typeof(RecipientOwningView))]
    [InlineData(typeof(RecipientOwningView), typeof(RecipientView))]
    public void GivenSharedRecipientViewModel_WhenViewsRemoved_ThenActiveUntilLastRemoved(Type firstType, Type secondType)
    {
        // Arrange
        AddMvvm();
        Services.AddSingleton<IMessenger>(new StrongReferenceMessenger());
        Services.AddSingleton<SharedRecipientViewModel>();
        var viewModel = Services.GetRequiredService<SharedRecipientViewModel>();
        var host = Render<PairHost>(parameters => parameters
            .Add(host => host.FirstType, firstType)
            .Add(host => host.SecondType, secondType));

        // Act
        host.Render(parameters => parameters.Add(host => host.IsSecondShown, false));
        var isActiveAfterSecond = viewModel.IsActive;
        host.Render(parameters => parameters.Add(host => host.IsFirstShown, false));
        var isActiveAfterBoth = viewModel.IsActive;
        host.Render(parameters => parameters.Add(host => host.IsFirstShown, true));

        // Assert
        isActiveAfterSecond.ShouldBeTrue();
        isActiveAfterBoth.ShouldBeFalse();
        viewModel.IsActive.ShouldBeTrue();
    }

    /// <summary>
    /// Tests that a View whose subscription to a shared recipient ViewModel throws does not deactivate that ViewModel when it
    /// is disposed, because it never registered as a View of it.
    /// </summary>
    /// <param name="viewType">The type of both Views.</param>
    [Theory]
    [InlineData(typeof(SubscriptionSwitchView))]
    [InlineData(typeof(SubscriptionSwitchLayout))]
    [InlineData(typeof(SubscriptionSwitchOwningView))]
    public async Task GivenSubscriptionThrowing_WhenSecondViewDisposed_ThenSharedViewModelStaysActive(Type viewType)
    {
        // Arrange
        AddMvvm();
        Services.AddSingleton<IMessenger>(new StrongReferenceMessenger());
        Services.AddSingleton<SubscriptionSwitchViewModel>();
        var viewModel = Services.GetRequiredService<SubscriptionSwitchViewModel>();
        var host = Render<PairHost>(parameters => parameters
            .Add(host => host.FirstType, viewType)
            .Add(host => host.SecondType, viewType)
            .Add(host => host.IsSecondShown, false));
        viewModel.IsSubscriptionThrowing = true;
        Should.Throw<InvalidOperationException>(() => host.Render(parameters => parameters.Add(host => host.IsSecondShown, true)));
        viewModel.IsSubscriptionThrowing = false;
        var secondView = (IAsyncDisposable)host.FindComponents<IComponent>()
            .Where(component => component.Instance.GetType() == viewType)
            .Select(component => component.Instance)
            .Last();

        // Act
        await secondView.DisposeAsync();

        // Assert
        viewModel.IsActive.ShouldBeTrue();
    }

    /// <summary>
    /// Tests that a View deactivates the transient recipient ViewModel it owns when it is removed.
    /// </summary>
    /// <param name="viewType">The type of the View.</param>
    [Theory]
    [InlineData(typeof(RecipientView))]
    [InlineData(typeof(RecipientLayout))]
    [InlineData(typeof(RecipientOwningView))]
    public void GivenOwnedTransientRecipientViewModel_WhenViewRemoved_ThenDeactivated(Type viewType)
    {
        // Arrange
        AddMvvm();
        Services.AddSingleton<IMessenger>(new StrongReferenceMessenger());
        Services.AddTransient<SharedRecipientViewModel>();
        var host = Render<PairHost>(parameters => parameters
            .Add(host => host.FirstType, viewType)
            .Add(host => host.IsSecondShown, false));
        var viewModel = ((IRecipientView)host.FindComponents<IComponent>().Single(component => component.Instance is IRecipientView).Instance).CurrentViewModel;

        // Act
        host.Render(parameters => parameters.Add(host => host.IsFirstShown, false));

        // Assert
        viewModel.IsActive.ShouldBeFalse();
    }

    /// <summary>
    /// Tests that a View whose ViewModel throws from <c>OnDeactivated</c> still stops forwarding ViewModel changes to its parent.
    /// </summary>
    /// <param name="childType">The type of the View.</param>
    [Theory]
    [InlineData(typeof(ThrowingDeactivationView))]
    [InlineData(typeof(ThrowingDeactivationLayout))]
    [InlineData(typeof(ThrowingDeactivationOwningView))]
    public async Task GivenThrowingOnDeactivated_WhenViewDisposed_ThenBindingHelperStillReleased(Type childType)
    {
        // Arrange
        AddMvvm();
        Services.AddSingleton<IMessenger>(new StrongReferenceMessenger());
        Services.AddSingleton<ThrowingDeactivationViewModel>();
        var viewModel = Services.GetRequiredService<ThrowingDeactivationViewModel>();
        var host = Render<BindingHost>(parameters => parameters.Add(host => host.ChildType, childType));
        var view = (IAsyncDisposable)host.FindComponents<IComponent>().Single(component => component.Instance.GetType() == childType).Instance;
        await Should.ThrowAsync<InvalidOperationException>(view.DisposeAsync().AsTask());

        // Act
        viewModel.Counter = 5;

        // Assert
        host.Instance.CallbackCount.ShouldBe(0);
    }

    /// <summary>
    /// Tests that a two-way binding callback runs on the renderer's dispatcher when the ViewModel changes on another thread.
    /// </summary>
    /// <param name="childType">The type of the View.</param>
    [Theory]
    [InlineData(typeof(BindingView))]
    [InlineData(typeof(BindingLayout))]
    [InlineData(typeof(BindingOwningView))]
    public async Task GivenViewModelChangedOnThreadPool_WhenBindingCallbackRuns_ThenItHasDispatcherAccess(Type childType)
    {
        // Arrange
        AddMvvm();
        Services.AddSingleton<BindingViewModel>();
        var viewModel = Services.GetRequiredService<BindingViewModel>();
        var host = Render<BindingHost>(parameters => parameters
            .Add(host => host.ChildType, childType)
            .Add(host => host.CheckAccess, () => Renderer.Dispatcher.CheckAccess()));

        // Act
        await Task.Run(() => viewModel.Counter = 7);

        // Assert
        host.WaitForAssertion(() => host.Instance.CallbackCount.ShouldBe(1));
        host.Instance.HadDispatcherAccess.ShouldBeTrue();
        host.Instance.Counter.ShouldBe(7);
    }

    /// <summary>
    /// Tests that an exception from a two-way binding callback reaches the renderer rather than being ignored.
    /// </summary>
    [Fact]
    public async Task GivenThrowingBindingCallback_WhenViewModelChanges_ThenRendererReceivesException()
    {
        // Arrange
        AddMvvm();
        Services.AddSingleton<BindingViewModel>();
        var viewModel = Services.GetRequiredService<BindingViewModel>();
        Render<BindingHost>(parameters => parameters
            .Add(host => host.ChildType, typeof(BindingView))
            .Add(host => host.IsCallbackThrowing, true));

        // Act
        await Task.Run(() => viewModel.Counter = 7);

        // Assert
        var exception = await Renderer.UnhandledException.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        exception.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Callback failed");
    }

    /// <summary>
    /// Registers the library with transient ViewModel disposal enabled.
    /// </summary>
    private void AddMvvm()
        => Services.AddMvvm(configuration => configuration.RegisterViewModelsFromAssemblyContaining<BunitContext>());

    /// <summary>
    /// Registers the library and the services of <see cref="ThrowingReleaseOwningView"/>.
    /// </summary>
    /// <param name="isReleaseThrowing">Whether the ViewModel's deactivation throws.</param>
    /// <param name="isScopeThrowing">Whether a scoped service throws when the scope disposes it.</param>
    /// <returns>The failures that the services throw.</returns>
    private ReleaseFailures AddThrowingReleaseServices(bool isReleaseThrowing, bool isScopeThrowing)
    {
        AddMvvm();
        var failures = new ReleaseFailures { IsReleaseThrowing = isReleaseThrowing, IsScopeThrowing = isScopeThrowing };
        Services.AddSingleton(failures);
        Services.AddSingleton<IMessenger>(new StrongReferenceMessenger());
        Services.AddScoped<ThrowingReleaseViewModel>();
        Services.AddScoped<ThrowingScopedService>();
        return failures;
    }

    /// <summary>
    /// The failures that the services of <see cref="ThrowingReleaseOwningView"/> throw. Each one is thrown once, so that the
    /// test context can dispose the View again at the end.
    /// </summary>
    public sealed class ReleaseFailures
    {
        /// <summary>
        /// Gets or sets a value indicating whether the ViewModel's deactivation throws.
        /// </summary>
        public bool IsReleaseThrowing { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the scoped service throws when it is disposed.
        /// </summary>
        public bool IsScopeThrowing { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the View's <c>DisposeAsyncCore</c> throws.
        /// </summary>
        public bool IsCoreThrowing { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the scope disposed the scoped service.
        /// </summary>
        public bool IsScopeDisposed { get; set; }

        /// <summary>
        /// Gets the exception that the ViewModel's deactivation throws.
        /// </summary>
        public InvalidOperationException ReleaseFailure { get; } = new("Deactivation failed");

        /// <summary>
        /// Gets the exception that the scoped service throws when it is disposed.
        /// </summary>
        public NotSupportedException ScopeFailure { get; } = new("Scope disposal failed");

        /// <summary>
        /// Gets the exception that the View's <c>DisposeAsyncCore</c> throws.
        /// </summary>
        public ArgumentException CoreFailure { get; } = new("Core cleanup failed");
    }

    /// <summary>
    /// A recipient ViewModel whose deactivation can throw.
    /// </summary>
    /// <param name="messenger">The messenger.</param>
    /// <param name="failures">The failures to throw.</param>
    public sealed class ThrowingReleaseViewModel(IMessenger messenger, ReleaseFailures failures) : RecipientViewModelBase(messenger)
    {
        /// <inheritdoc/>
        protected override void OnDeactivated()
        {
            base.OnDeactivated();
            if (failures.IsReleaseThrowing)
            {
                failures.IsReleaseThrowing = false;
                throw failures.ReleaseFailure;
            }
        }
    }

    /// <summary>
    /// A scoped service that can throw when the scope disposes it.
    /// </summary>
    /// <param name="failures">The failures to throw.</param>
    public sealed class ThrowingScopedService(ReleaseFailures failures) : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose()
        {
            failures.IsScopeDisposed = true;
            if (failures.IsScopeThrowing)
            {
                failures.IsScopeThrowing = false;
                throw failures.ScopeFailure;
            }
        }
    }

    /// <summary>
    /// An owning View that resolves <see cref="ThrowingScopedService"/> from its scope.
    /// </summary>
    public sealed class ThrowingReleaseOwningView : MvvmOwningComponentBase<ThrowingReleaseViewModel>
    {
        /// <summary>
        /// Gets or sets the failures to throw.
        /// </summary>
        [Inject]
        private ReleaseFailures Failures { get; set; } = null!;

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            base.OnInitialized();
            ScopedServices.GetRequiredService<ThrowingScopedService>();
        }

        /// <inheritdoc/>
        protected override async ValueTask DisposeAsyncCore()
        {
            await base.DisposeAsyncCore();
            if (Failures.IsCoreThrowing)
            {
                Failures.IsCoreThrowing = false;
                throw Failures.CoreFailure;
            }
        }
    }

    /// <summary>
    /// A View that exposes its recipient ViewModel.
    /// </summary>
    public interface IRecipientView
    {
        /// <summary>
        /// Gets the ViewModel the View resolved.
        /// </summary>
        SharedRecipientViewModel CurrentViewModel { get; }
    }

    /// <summary>
    /// A recipient ViewModel that several Views can share.
    /// </summary>
    /// <param name="messenger">The messenger.</param>
    public sealed class SharedRecipientViewModel(IMessenger messenger) : RecipientViewModelBase(messenger);

    /// <summary>
    /// A View of a recipient ViewModel.
    /// </summary>
    public sealed class RecipientView : MvvmComponentBase<SharedRecipientViewModel>, IRecipientView
    {
        /// <inheritdoc/>
        public SharedRecipientViewModel CurrentViewModel => ViewModel;
    }

    /// <summary>
    /// A layout of a recipient ViewModel.
    /// </summary>
    public sealed class RecipientLayout : MvvmLayoutComponentBase<SharedRecipientViewModel>, IRecipientView
    {
        /// <inheritdoc/>
        public SharedRecipientViewModel CurrentViewModel => ViewModel;
    }

    /// <summary>
    /// An owning View of a recipient ViewModel.
    /// </summary>
    public sealed class RecipientOwningView : MvvmOwningComponentBase<SharedRecipientViewModel>, IRecipientView
    {
        /// <inheritdoc/>
        public SharedRecipientViewModel CurrentViewModel => ViewModel;

        /// <summary>
        /// Replaces the View's ViewModel through the setter.
        /// </summary>
        /// <param name="viewModel">The ViewModel to assign.</param>
        public void AssignViewModel(SharedRecipientViewModel viewModel)
            => ViewModel = viewModel;
    }

    /// <summary>
    /// Renders up to two Views of the given types.
    /// </summary>
    public sealed class PairHost : ComponentBase
    {
        /// <summary>
        /// Gets or sets the type of the first View.
        /// </summary>
        [Parameter]
        public Type FirstType { get; set; } = null!;

        /// <summary>
        /// Gets or sets the type of the second View.
        /// </summary>
        [Parameter]
        public Type? SecondType { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the first View is rendered.
        /// </summary>
        [Parameter]
        public bool IsFirstShown { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the second View is rendered.
        /// </summary>
        [Parameter]
        public bool IsSecondShown { get; set; } = true;

        /// <inheritdoc/>
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (IsFirstShown)
            {
                builder.OpenComponent(0, FirstType);
                builder.CloseComponent();
            }

            if (IsSecondShown && SecondType is not null)
            {
                builder.OpenComponent(1, SecondType);
                builder.CloseComponent();
            }
        }
    }

    /// <summary>
    /// A recipient ViewModel whose <see cref="INotifyPropertyChanged.PropertyChanged"/> subscription can throw.
    /// </summary>
    /// <param name="messenger">The messenger.</param>
    public sealed class SubscriptionSwitchViewModel(IMessenger messenger) : RecipientViewModelBase(messenger), System.ComponentModel.INotifyPropertyChanged
    {
        /// <summary>
        /// Gets or sets a value indicating whether a subscription to <see cref="INotifyPropertyChanged.PropertyChanged"/> throws.
        /// </summary>
        public bool IsSubscriptionThrowing { get; set; }

        /// <inheritdoc/>
        event System.ComponentModel.PropertyChangedEventHandler? System.ComponentModel.INotifyPropertyChanged.PropertyChanged
        {
            add
            {
                if (IsSubscriptionThrowing)
                {
                    throw new InvalidOperationException("Subscription failed");
                }

                PropertyChanged += value;
            }

            remove => PropertyChanged -= value;
        }
    }

    /// <summary>
    /// A View of <see cref="SubscriptionSwitchViewModel"/>.
    /// </summary>
    public sealed class SubscriptionSwitchView : MvvmComponentBase<SubscriptionSwitchViewModel>;

    /// <summary>
    /// A layout of <see cref="SubscriptionSwitchViewModel"/>.
    /// </summary>
    public sealed class SubscriptionSwitchLayout : MvvmLayoutComponentBase<SubscriptionSwitchViewModel>;

    /// <summary>
    /// An owning View of <see cref="SubscriptionSwitchViewModel"/>.
    /// </summary>
    public sealed class SubscriptionSwitchOwningView : MvvmOwningComponentBase<SubscriptionSwitchViewModel>;

    /// <summary>
    /// A ViewModel with one two-way bound View parameter.
    /// </summary>
    public partial class BindingViewModel : ViewModelBase
    {
        [ObservableProperty]
        [property: ViewParameter]
        private int _counter;
    }

    /// <summary>
    /// A ViewModel that changes its View parameter while it is disposed.
    /// </summary>
    public sealed class NotifyingOnDisposeViewModel : BindingViewModel
    {
        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            Counter = 99;
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// A recipient ViewModel with one two-way bound View parameter, whose deactivation throws.
    /// </summary>
    public sealed partial class ThrowingDeactivationViewModel(IMessenger messenger) : RecipientViewModelBase(messenger)
    {
        [ObservableProperty]
        [property: ViewParameter]
        private int _counter;

        /// <inheritdoc/>
        protected override void OnDeactivated()
        {
            base.OnDeactivated();
            throw new InvalidOperationException("Deactivation failed");
        }
    }

    /// <summary>
    /// Renders a View of the given type with a two-way binding to its <c>Counter</c> parameter.
    /// </summary>
    public sealed class BindingHost : ComponentBase
    {
        /// <summary>
        /// Gets or sets the type of the View.
        /// </summary>
        [Parameter]
        public Type ChildType { get; set; } = null!;

        /// <summary>
        /// Gets or sets the check of the renderer's dispatcher that the callback records.
        /// </summary>
        [Parameter]
        public Func<bool>? CheckAccess { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the callback throws.
        /// </summary>
        [Parameter]
        public bool IsCallbackThrowing { get; set; }

        /// <summary>
        /// Gets the bound value.
        /// </summary>
        public int Counter { get; private set; }

        /// <summary>
        /// Gets the number of times the callback ran.
        /// </summary>
        public int CallbackCount { get; private set; }

        /// <summary>
        /// Gets a value indicating whether the callback had access to the renderer's dispatcher.
        /// </summary>
        public bool HadDispatcherAccess { get; private set; }

        /// <inheritdoc/>
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent(0, ChildType);
            builder.AddAttribute(1, "Counter", Counter);
            builder.AddAttribute(2, "CounterChanged", EventCallback.Factory.Create<int>(this, value =>
            {
                CallbackCount++;
                HadDispatcherAccess = CheckAccess?.Invoke() ?? false;
                if (IsCallbackThrowing)
                {
                    throw new InvalidOperationException("Callback failed");
                }

                Counter = value;
            }));
            builder.CloseComponent();
        }
    }

    /// <summary>
    /// A View with a two-way bound <c>Counter</c> parameter.
    /// </summary>
    public sealed class BindingView : MvvmComponentBase<BindingViewModel>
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
        public EventCallback<int> CounterChanged { get; set; }
    }

    /// <summary>
    /// A layout with a two-way bound <c>Counter</c> parameter.
    /// </summary>
    public sealed class BindingLayout : MvvmLayoutComponentBase<BindingViewModel>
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
        public EventCallback<int> CounterChanged { get; set; }
    }

    /// <summary>
    /// An owning View with a two-way bound <c>Counter</c> parameter.
    /// </summary>
    public sealed class BindingOwningView : MvvmOwningComponentBase<BindingViewModel>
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
        public EventCallback<int> CounterChanged { get; set; }
    }

    /// <summary>
    /// An owning View of a ViewModel that changes its View parameter while it is disposed.
    /// </summary>
    public sealed class NotifyingOnDisposeOwningView : MvvmOwningComponentBase<NotifyingOnDisposeViewModel>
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
        public EventCallback<int> CounterChanged { get; set; }
    }

    /// <summary>
    /// An owning View that counts its render requests.
    /// </summary>
    public sealed class RenderRequestCountingOwningView : MvvmOwningComponentBase<BindingViewModel>
    {
        /// <summary>
        /// Gets the ViewModel the View holds.
        /// </summary>
        public BindingViewModel CurrentViewModel => ViewModel;

        /// <summary>
        /// Gets the number of render requests, such as calls of <c>StateHasChanged</c>. A released View declines each request.
        /// </summary>
        public int RenderRequestCount { get; private set; }

        /// <summary>
        /// Replaces the View's ViewModel through the setter.
        /// </summary>
        /// <param name="viewModel">The ViewModel to assign.</param>
        public void AssignViewModel(BindingViewModel viewModel)
            => ViewModel = viewModel;

        /// <inheritdoc/>
        protected override bool ShouldRender()
        {
            RenderRequestCount++;
            return base.ShouldRender();
        }
    }

    /// <summary>
    /// A View whose ViewModel throws from <c>OnDeactivated</c>.
    /// </summary>
    public sealed class ThrowingDeactivationView : MvvmComponentBase<ThrowingDeactivationViewModel>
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
        public EventCallback<int> CounterChanged { get; set; }
    }

    /// <summary>
    /// A layout whose ViewModel throws from <c>OnDeactivated</c>.
    /// </summary>
    public sealed class ThrowingDeactivationLayout : MvvmLayoutComponentBase<ThrowingDeactivationViewModel>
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
        public EventCallback<int> CounterChanged { get; set; }
    }

    /// <summary>
    /// An owning View whose ViewModel throws from <c>OnDeactivated</c>.
    /// </summary>
    public sealed class ThrowingDeactivationOwningView : MvvmOwningComponentBase<ThrowingDeactivationViewModel>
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
        public EventCallback<int> CounterChanged { get; set; }
    }

    /// <summary>
    /// An owning View whose asynchronous and synchronous cleanup can throw after reaching the base class.
    /// </summary>
    public sealed class ThrowingCleanupOwningView : MvvmOwningComponentBase<IDisposalTrackingViewModel>
    {
        /// <summary>
        /// Gets or sets a value indicating whether <see cref="DisposeAsyncCore"/> throws.
        /// </summary>
        public bool IsCoreThrowing { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether <see cref="Dispose(bool)"/> throws.
        /// </summary>
        public bool IsDisposeThrowing { get; set; }

        /// <summary>
        /// Gets the exception that <see cref="DisposeAsyncCore"/> throws.
        /// </summary>
        public InvalidOperationException CoreFailure { get; } = new("Core cleanup failed");

        /// <summary>
        /// Gets the exception that <see cref="Dispose(bool)"/> throws.
        /// </summary>
        public NotSupportedException DisposeFailure { get; } = new("Cleanup failed");

        /// <inheritdoc/>
        protected override async ValueTask DisposeAsyncCore()
        {
            await base.DisposeAsyncCore();
            if (IsCoreThrowing)
            {
                throw CoreFailure;
            }
        }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && IsDisposeThrowing)
            {
                // Throw once, so that the test context can dispose the View again at the end
                IsDisposeThrowing = false;
                throw DisposeFailure;
            }
        }
    }
}
