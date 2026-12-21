namespace Allotment.Domain.Planning;

/// <summary>
/// The part of a commitment that goes out of one plot: its parts over the parts of all the line's shares.
/// </summary>
public sealed record PlanShare(int PlotId, decimal Parts = 1);