namespace Allotment.Services;

/// <summary>
/// The <c>Demo</c> section of configuration: whether visitors can look round Allotment as the shared, read-only
/// demo user, and how long its content is kept before it is built afresh.
/// </summary>
public sealed class DemoOptions
{
    public const string SectionName = "Demo";

    /// <summary>
    /// With this off there is no demo: nothing is built and nobody can sign in as its user.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// The demo is built again when it is older than this, so its dates do not grow stale.
    /// </summary>
    public int RebuildAfterDays { get; set; } = 30;
}