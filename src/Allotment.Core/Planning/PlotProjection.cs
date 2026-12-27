namespace Allotment.Core;

/// <summary>
/// A plot's months ahead, as the plan says they go.
/// </summary>
/// <param name="Plot">The plot, as the user is handed it.</param>
/// <param name="Months">The months, the first one first; none when a rate is missing.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none; null when the months are there.</param>
public sealed record PlotProjection(PlotSummary Plot, IReadOnlyList<Monthly<ProjectedPlot>> Months, string? MissingRate = null);