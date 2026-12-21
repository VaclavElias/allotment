namespace Allotment.Domain.Planning;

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
    IReadOnlyList<ProjectedLine> Commitments);