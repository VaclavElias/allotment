namespace Allotment.Web.Configuration;

/// <summary>
/// The <c>App</c> section of configuration: what the app says about itself in its footer, and the zone its day is in.
/// </summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    public string Version { get; set; } = "";

    /// <summary>
    /// The time zone the app's day is in, by its name, such as <c>Europe/London</c>; empty for the server's own.
    /// A hosted app says it outright, since its server's zone is whatever the host chose.
    /// </summary>
    public string TimeZone { get; set; } = "";
}