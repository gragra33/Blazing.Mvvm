using System.Runtime.CompilerServices;
using Blazing.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Blazing.Mvvm.Components;

/// <summary>
/// Counts the Views of each <see cref="ObservableRecipient"/> ViewModel, so that a ViewModel shared by several Views, such as
/// a layout and a page, stays active until the last of those Views is released.
/// </summary>
/// <remarks>
/// The Views never activate a ViewModel: a <see cref="RecipientViewModelBase"/> activates itself when it is initialized. A
/// View registers its ViewModel before it initializes it, so that a release by another View in between cannot deactivate it.
/// <para>
/// The last View also deactivates a ViewModel that application code activated itself, for example a singleton that the
/// application activated at startup.
/// </para>
/// <para>
/// The deactivation runs under a lock for that ViewModel, so <see cref="ObservableRecipient.OnDeactivated"/> and its
/// messenger calls also run under that lock. A handler must not wait for another View of the same ViewModel, because that
/// View can wait for the same lock.
/// </para>
/// </remarks>
internal static class ViewModelViews
{
    private static readonly ConditionalWeakTable<ObservableRecipient, ViewCount> ViewCounts = new();

    /// <summary>
    /// Registers a View of <paramref name="viewModel"/>.
    /// </summary>
    /// <param name="viewModel">The ViewModel that the View subscribed to.</param>
    public static void Add(IViewModelBase viewModel)
    {
        if (viewModel is not ObservableRecipient recipient)
        {
            return;
        }

        var viewCount = ViewCounts.GetValue(recipient, _ => new ViewCount());
        lock (viewCount)
        {
            viewCount.Value++;
        }
    }

    /// <summary>
    /// Releases a View of <paramref name="viewModel"/>, and deactivates the ViewModel when no View is left.
    /// </summary>
    /// <param name="viewModel">The ViewModel that the View subscribed to.</param>
    public static void Remove(IViewModelBase viewModel)
    {
        if (viewModel is not ObservableRecipient recipient)
        {
            return;
        }

        var viewCount = ViewCounts.GetValue(recipient, _ => new ViewCount());
        lock (viewCount)
        {
            viewCount.Value = Math.Max(viewCount.Value - 1, 0);
            if (viewCount.Value == 0)
            {
                recipient.IsActive = false;
            }
        }
    }

    /// <summary>
    /// The number of Views of one ViewModel.
    /// </summary>
    private sealed class ViewCount
    {
        /// <summary>
        /// The number of Views.
        /// </summary>
        public int Value;
    }
}
