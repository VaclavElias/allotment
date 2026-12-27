namespace Allotment.Web.Components.Shared;

/// <summary>
/// One of the sums the overview shows of a month: its name, how it is read from the month's sums, the tab of a
/// pool's page that it comes from, and whether it can fall below nothing, which is then shown as a shortfall.
/// The cards and the table of the months ahead take theirs from here, so both name and order them alike.
/// </summary>
public sealed record OverviewFigure(string Title, Func<OverviewSums, decimal> Of, string? Tab, string LeadsTo, bool IsWide = false, bool CanBeShort = false)
{
    private static readonly OverviewFigure _comesIn = new("Comes in", sums => sums.Income, "lines", "its incomes, on the Lines tab");
    private static readonly OverviewFigure _allotted = new("Allotted", sums => sums.Allotted, "allotments", "its allotments", IsWide: true);
    private static readonly OverviewFigure _goesOut = new("Goes out", sums => sums.Spent, "lines", "its commitments, on the Lines tab", IsWide: true);
    private static readonly OverviewFigure _notAllotted = new("Not allotted", sums => sums.Remainder, null, "its months", CanBeShort: true);
    private static readonly OverviewFigure _inPlots = new("In plots", sums => sums.InPlots, "plots", "its plots", CanBeShort: true);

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
    /// Where the sum comes from on a pool's page. The months are the page's first tab, which needs no name in
    /// the address.
    /// </summary>
    public string AddressIn(PoolSummary pool)
    {
        ArgumentNullException.ThrowIfNull(pool);

        return Tab is null ? $"pools/{pool.Id}" : $"pools/{pool.Id}?tab={Tab}";
    }

    /// <summary>
    /// The colour of a shortfall where what is held is below nothing, which is when the plan allots or spends
    /// more than there is.
    /// </summary>
    public string? DangerClass(OverviewSums sums) => CanBeShort && Of(sums) < 0 ? "fg-danger" : null;
}