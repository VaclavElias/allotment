namespace Allotment.Core;

/// <summary>
/// A plot's weight where an amount is divided between plots, a commitment's or a record's: its parts over the
/// parts of all of them. Two of 2 and 1 are two thirds and one third.
/// </summary>
public sealed record PlotShare(int PlotId, decimal Parts = 1);