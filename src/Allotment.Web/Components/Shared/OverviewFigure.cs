namespace Allotment.Web.Components.Shared;

/// <summary>
/// One of the sums the overview shows of a month: its name, how it is read from the month's sums, the tab of a
/// pool's page that it comes from, and whether it can fall below nothing, which is then shown as a shortfall.
/// The cards and the table of the months ahead take theirs from here, so both name and order them alike.
/// </summary>
/// <param name="Title">What the sum is called.</param>
/// <param name="Of">How it is read from a month's sums.</param>
/// <param name="Tab">The tab of a pool's page it comes from.</param>
/// <param name="LeadsTo">What that tab is called in a link's title.</param>
/// <param name="IsWide">True for one a narrow table leaves out.</param>
/// <param name="CanBeShort">True for one that can fall below nothing.</param>
/// <param name="ChartTheme">The theme of the chart that draws it over the months ahead; null for one that has no chart.</param>
public sealed record OverviewFigure(string Title, Func<OverviewSums, decimal> Of, PoolTab Tab, string LeadsTo, bool IsWide = false, bool CanBeShort = false, string? ChartTheme = null)
{
    private static readonly OverviewFigure _comesIn = new("Comes in", sums => sums.Income, PoolTab.Lines, "its incomes, on the Lines tab");
    private static readonly OverviewFigure _allotted = new("Allotted", sums => sums.Allotted, PoolTab.Allotments, "its allotments", IsWide: true);
    private static readonly OverviewFigure _goesOut = new("Goes out", sums => sums.Spent, PoolTab.Lines, "its commitments, on the Lines tab", IsWide: true);
    private static readonly OverviewFigure _notAllotted = new("Not allotted", sums => sums.Remainder, PoolTab.Months, "its months", CanBeShort: true, ChartTheme: "theme-primary");
    private static readonly OverviewFigure _inPlots = new("In plots", sums => sums.InPlots, PoolTab.Plots, "its plots", CanBeShort: true, ChartTheme: "theme-park");

    /// <summary>
    /// What moved in the month: what came in, what the allotments took of it and what went out of the plots.
    /// </summary>
    public static OverviewFigure[] Moved { get; } = [_comesIn, _allotted, _goesOut];

    /// <summary>
    /// What is held at the month's end: what no plot was given, and what the plots hold.
    /// </summary>
    public static OverviewFigure[] Held { get; } = [_notAllotted, _inPlots];

    /// <summary>
    /// All of them, in the order of a table's columns. Below md a table shows only those that are not
    /// <see cref="IsWide"/>, which say where the plan stands, so it has room.
    /// </summary>
    public static OverviewFigure[] All { get; } = [.. Moved, .. Held];

    /// <summary>
    /// Where the sum comes from on a pool's page.
    /// </summary>
    public string AddressIn(PoolSummary pool)
    {
        ArgumentNullException.ThrowIfNull(pool);

        return PoolAddress.Of(pool.Id, Tab);
    }

    /// <summary>
    /// The colour of a shortfall where what is held is below nothing, which is when the plan allots or spends
    /// more than there is.
    /// </summary>
    public string? DangerClass(OverviewSums sums) => CanBeShort && Of(sums) < 0 ? "fg-danger" : null;
}