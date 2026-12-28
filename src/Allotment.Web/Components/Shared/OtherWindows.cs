using Microsoft.AspNetCore.Components.Authorization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Joins this window to the signed-in user's other ones (<see cref="ChangeRelay"/>) for as long as the shell is
/// shown, so that what is changed in one shows in the others, each page reading again as for a change of its
/// own. It draws nothing.
/// </summary>
public sealed class OtherWindows(ChangeRelay relay, ChangeNotifier changes) : CancellableComponent
{
    private IDisposable? _membership;

    [CascadingParameter]
    private Task<AuthenticationState>? AuthenticationState { get; set; }

    // Only a circuit joins: the page as it is first sent is drawn for a request, whose notifier no page hears.
    // The shell is shown to a visitor who is not signed in too, where the router says so, and nobody has such
    // a window.
    protected override async Task OnInitializedAsync()
    {
        if (!RendererInfo.IsInteractive || AuthenticationState is null) return;

        if ((await AuthenticationState).User.GetUserId() is not { } userId) return;

        // The news comes from another window's code, so it goes back through this one's renderer, and a failure
        // of a page that hears it stays in this window, which shows it.
        _membership = relay.Join(userId, changes, work => InvokeFromOutside(() =>
        {
            work();

            return Task.CompletedTask;
        }));
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            _membership?.Dispose();
        }

        base.Dispose(isDisposing);
    }
}