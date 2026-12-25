namespace Allotment.Domain.Records;

/// <summary>
/// What the plan said went out of one plot and what the records say went out of it.
/// </summary>
/// <param name="PlotId">The plot's id.</param>
/// <param name="Amount">
/// What its commitments said, and what the records say went out of it less what came back into it: below zero
/// where more came back.
/// </param>
public sealed record ComparedPlot(int PlotId, ComparedAmount Amount);