namespace Allotment.Services;

/// <summary>
/// What an external provider says about the person who has just signed in.
/// </summary>
/// <param name="Provider">The provider's name, such as <c>google</c>.</param>
/// <param name="ProviderKey">The provider's own, stable id of the person; never the email address.</param>
public sealed record ExternalLogin(string Provider, string ProviderKey, string DisplayName, string Email, string? AvatarUrl);