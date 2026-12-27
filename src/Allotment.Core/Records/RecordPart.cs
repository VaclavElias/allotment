namespace Allotment.Core;

/// <summary>
/// One part of a record that is given to plots, as the user sees it: the plot, its weight among the record's
/// parts and what the part comes to. What it comes to is worked out over every part of the record, a part the
/// user does not see too, so the parts a user is handed need not add up to the record.
/// </summary>
/// <param name="Plot">The plot the part is given to.</param>
/// <param name="Parts">The plot's weight among the parts.</param>
/// <param name="Amount">What the part comes to, in the currency of the record's account, with the record's sign.</param>
public sealed record RecordPart(NamedPlot Plot, decimal Parts, decimal Amount)
{
    public int PlotId => Plot.Id;
}