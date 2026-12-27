namespace Allotment.Core;

/// <summary>
/// A plot's weight where an amount is divided between plots, a commitment's or a record's: its parts over the
/// parts of all of them. Two of 2 and 1 are two thirds and one third. It comes with the currency of the
/// plot's pool, of a plot the user does not see too: what the plot takes of the amount is in that currency
/// (<see cref="Shares"/>).
/// </summary>
public sealed record PlotShare(int PlotId, string Currency, decimal Parts = 1);