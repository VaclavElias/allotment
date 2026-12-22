using Allotment.Domain.Planning;

namespace Allotment.Services;

/// <summary>
/// One month of a pool: what came in, what was allotted and what remains, and each of its plots that has started.
/// </summary>
public sealed record PoolMonth(Month Month, ProjectedPool Sums)
{
    /// <summary>
    /// A plot's sums in this month; null when the plot has not started by then.
    /// </summary>
    public ProjectedPlot? Of(int plotId) => Sums.Plots.FirstOrDefault(plot => plot.PlotId == plotId);
}