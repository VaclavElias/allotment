using Microsoft.AspNetCore.Components.Authorization;

namespace Allotment.Tests.Database;

/// <summary>
/// Stands in for the circuit's authentication state in a test: the given user is the one signed in,
/// read only when the test says so.
/// </summary>
public sealed class SignedInUser(User user, bool isReadOnly = false) : AuthenticationStateProvider
{
    public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
        Task.FromResult(new AuthenticationState(AllotmentPrincipal.Create(user, isReadOnly)));
}