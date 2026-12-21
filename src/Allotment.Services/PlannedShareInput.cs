namespace Allotment.Services;

/// <summary>
/// A plot a commitment goes out of, with the share's weight: its parts over the parts of all the shares.
/// </summary>
public readonly record struct PlannedShareInput(int PlotId, decimal Parts = 1);