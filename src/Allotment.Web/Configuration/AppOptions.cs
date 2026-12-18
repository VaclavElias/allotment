namespace Allotment.Web.Configuration;

/// <summary>
/// The <c>App</c> section of configuration: what the app says about itself in its footer.
/// </summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    public string Version { get; set; } = "";
}