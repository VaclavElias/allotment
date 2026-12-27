using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace Allotment.Services;

/// <summary>
/// Gives the services the id of the user who owns the current circuit or request, and refuses a change for a
/// user who may only look. A service method that reads asks <see cref="GetIdAsync"/>; one that changes something
/// asks <see cref="GetIdForWritingAsync"/>, and one that returns what it made <see cref="GetIdForCreatingAsync"/>.
/// </summary>
public class CurrentUser(AuthenticationStateProvider authenticationStateProvider)
{
    /// <summary>
    /// Raised when a change was refused because the user is read only, so the shell can say that nothing was saved.
    /// </summary>
    public event Action? ChangeRefused;

    /// <summary>
    /// Returns the signed-in user's id. Every query filters on it; there is no query without an owner.
    /// </summary>
    public async Task<int> GetIdAsync() => GetId(await GetUserAsync());

    /// <summary>
    /// Says whether the signed-in user may only look, as the demo's user.
    /// </summary>
    public async Task<bool> IsReadOnlyAsync() => (await GetUserAsync()).IsReadOnly();

    /// <summary>
    /// Returns the signed-in user's id for a method that changes something, or <c>null</c> for a read-only user,
    /// for whom the method returns without doing anything: <c>if (await currentUser.GetIdForWritingAsync() is not { } userId) return;</c>
    /// </summary>
    public async Task<int?> GetIdForWritingAsync()
    {
        var user = await GetUserAsync();
        var userId = GetId(user);

        if (!user.IsReadOnly()) return userId;

        ChangeRefused?.Invoke();

        return null;
    }

    /// <summary>
    /// Returns the signed-in user's id for a method that returns what it creates, and so cannot quietly do nothing.
    /// It throws for a read-only user: the controls that create are disabled for one, so only a forged request gets here.
    /// </summary>
    public async Task<int> GetIdForCreatingAsync() =>
        await GetIdForWritingAsync()
        ?? throw new InvalidOperationException("This user is read only, so nothing can be added. Sign in with an account of your own.");

    // The state is read on every call and never kept, so there is nothing to refresh when it changes.
    private async Task<ClaimsPrincipal> GetUserAsync()
    {
#pragma warning disable BL0013
        var state = await authenticationStateProvider.GetAuthenticationStateAsync();
#pragma warning restore BL0013

        return state.User;
    }

    private static int GetId(ClaimsPrincipal user) =>
        user.GetUserId()
        ?? throw new InvalidOperationException("Nobody is signed in. A page that uses the user's data must require a signed-in user.");
}