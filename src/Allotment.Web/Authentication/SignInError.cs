namespace Allotment.Web.Authentication;

/// <summary>
/// Why a sign-in ended on the welcome page: an endpoint puts one of these in the address, and the page says it in words.
/// </summary>
internal static class SignInError
{
    internal const string NotConfigured = "not-configured";
    internal const string DemoNotReady = "demo-not-ready";
    internal const string Failed = "failed";

    /// <summary>
    /// The name the error has in the welcome page's address.
    /// </summary>
    internal const string QueryName = "error";

    /// <summary>
    /// The address of the welcome page that shows the error.
    /// </summary>
    internal static string PathFor(string error) => $"{AuthenticationExtensions.SignInPath}?{QueryName}={error}";

    /// <summary>
    /// What the welcome page says for the error in its address, or null when the address has none.
    /// An error the page does not know is said as a sign-in that did not work.
    /// </summary>
    internal static string? MessageFor(string? error) => error switch
    {
        null or "" => null,
        NotConfigured => "This way of signing in is not configured on this server.",
        DemoNotReady => "The demo is not ready yet. Please try again in a moment.",
        _ => "Signing in did not work. Please try again."
    };
}