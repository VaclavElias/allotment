namespace Allotment.Web.Seasons;

/// <summary>
/// The <c>Season</c> section of configuration: which seasonal look is on, and how lively it is.
/// </summary>
public sealed class SeasonOptions
{
    public const string SectionName = "Season";

    public Season Current { get; set; }

    /// <summary>
    /// How many leaves drift in autumn. The other seasons scale their motion with this number. Zero keeps the park still.
    /// </summary>
    public int DriftingLeaves { get; set; } = 6;
}