namespace Allotment.Core;

/// <summary>
/// A plot in one month, in its pool's currency: what the rules gave it, what went out of it, and the balance
/// at the month's end.
/// </summary>
public sealed record ProjectedPlot(
    int PlotId,
    decimal Received,
    decimal Spent,
    decimal Balance,
    IReadOnlyList<ProjectedAllotment> Allotments,
    IReadOnlyList<ProjectedLine> Commitments)
{
    /// <summary>
    /// The same month as somebody with access to these pools is handed it: every allotment with the end that
    /// user sees (<see cref="ProjectedAllotment.SeenWith"/>).
    /// </summary>
    public ProjectedPlot SeenWith(IReadOnlySet<int> poolIds)
    {
        ArgumentNullException.ThrowIfNull(poolIds);

        return this with { Allotments = [.. Allotments.Select(allotment => allotment.SeenWith(poolIds))] };
    }
}