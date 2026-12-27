using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Allotment.Web.Authentication;

/// <summary>
/// Says who a circuit works for, once, as it opens. The services of a circuit are in a scope of their own, which
/// the middleware of a request does not reach, and Blazor runs this before it makes the circuit's first component.
/// </summary>
internal sealed class CurrentUserCircuitHandler(AuthenticationStateProvider stateProvider, CurrentUser currentUser) : CircuitHandler
{
    public override async Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        // A circuit keeps the user it was opened with: nothing changes its state afterwards, so there is
        // no change to listen for.
#pragma warning disable BL0013
        var state = await stateProvider.GetAuthenticationStateAsync();
#pragma warning restore BL0013

        currentUser.Set(state.User);
    }
}