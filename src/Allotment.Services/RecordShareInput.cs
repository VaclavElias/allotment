namespace Allotment.Services;

/// <summary>
/// A plot a record is given to, with the share's weight: its parts over the parts of all the shares.
/// </summary>
public readonly record struct RecordShareInput(int PlotId, decimal Parts = 1);