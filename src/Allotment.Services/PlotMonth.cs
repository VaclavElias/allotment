using Allotment.Domain.Planning;

namespace Allotment.Services;

/// <summary>
/// One month of a plot: what the allotments gave it, what went out of it and what it holds at the month's end.
/// </summary>
public sealed record PlotMonth(Month Month, ProjectedPlot Sums);