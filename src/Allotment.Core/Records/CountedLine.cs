namespace Allotment.Core;

/// <summary>
/// The planned line a record pays, or is, as the sums see it: an income, or a commitment with the plots it
/// goes out of, all of them.
/// </summary>
/// <param name="Id">The line's id.</param>
/// <param name="Kind">An income or a commitment.</param>
/// <param name="Shares">A commitment's plots with their parts; none for an income, and for a commitment that goes out of no plot.</param>
public sealed record CountedLine(int Id, PlannedLineKind Kind, IReadOnlyList<PlotShare> Shares);