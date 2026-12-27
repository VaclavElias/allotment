namespace Allotment.Core;

/// <summary>
/// One part of an amount that is divided between plots, a commitment's or a record's, as the user sees it:
/// the plot, its weight among the parts and what the part comes to. What it comes to is worked out over every
/// part, a part the user does not see too, so the parts a user is handed need not add up to the whole.
/// </summary>
/// <param name="Plot">The plot the part is of.</param>
/// <param name="Parts">The plot's weight among the parts.</param>
/// <param name="Amount">
/// What the part comes to, in the currency of what is divided: of a record with the record's sign, of a
/// commitment above zero.
/// </param>
public sealed record PlotPart(NamedPlot Plot, decimal Parts, decimal Amount)
{
    public int PlotId => Plot.Id;
}