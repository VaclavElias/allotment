namespace Allotment.Services;

/// <summary>
/// What the demo user owns. So far that is nothing but the user: the made-up household comes with the plan (D18).
/// It is code, so it follows the model. Change <see cref="Version"/> with the content, and a running demo is
/// replaced at the next start.
/// </summary>
internal sealed class DemoContent
{
    /// <summary>
    /// The provider of the demo user's login; its key is <see cref="Version"/>.
    /// </summary>
    internal const string Provider = "demo";

    internal const string Version = "1";

    private DemoContent(DateTime now)
    {
        User = new User { DisplayName = "Demo visitor", Email = "demo@allotment.invalid", CreatedAt = now };
        User.Logins.Add(new UserLogin { Provider = Provider, ProviderKey = Version });
    }

    /// <summary>
    /// The demo user with its login.
    /// </summary>
    internal User User { get; }

    /// <summary>
    /// Builds the content as one graph that is not saved yet.
    /// </summary>
    internal static DemoContent Create(DateTime now) => new(now);
}