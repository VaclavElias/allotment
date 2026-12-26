namespace Allotment.Domain.Records;

/// <summary>
/// One month of a plot, its plan beside its records.
/// </summary>
public sealed record ComparedPlotMonth(Month Month, ComparedPlotSums Sums);