using System.Globalization;
using System.Security.Claims;

namespace Allotment.Services;

/// <summary>
/// The signed-in user as claims: what the cookie carries. The name identifier is Allotment's user id, not the provider's.
/// </summary>
public static class AllotmentPrincipal
{
    public const string AvatarClaimType = "picture";

    private const string ReadOnlyClaimType = "allotment:read-only";
    private const string AuthenticationType = "Allotment";

    /// <summary>
    /// Builds the claims of a user. A read-only user, the demo's, can look at everything and change nothing:
    /// <see cref="CurrentUser"/> refuses every change for it.
    /// </summary>
    public static ClaimsPrincipal Create(User user, bool isReadOnly = false)
    {
        ArgumentNullException.ThrowIfNull(user);

        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email)
        ];

        if (!string.IsNullOrEmpty(user.AvatarUrl))
        {
            claims.Add(new(AvatarClaimType, user.AvatarUrl));
        }

        if (isReadOnly)
        {
            claims.Add(new(ReadOnlyClaimType, bool.TrueString));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, AuthenticationType));
    }

    /// <summary>
    /// Returns Allotment's user id, or <c>null</c> when nobody is signed in.
    /// </summary>
    public static int? GetUserId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
    }

    /// <summary>
    /// Says whether the signed-in user may only look, as the demo's user.
    /// </summary>
    public static bool IsReadOnly(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        return principal.HasClaim(ReadOnlyClaimType, bool.TrueString);
    }
}