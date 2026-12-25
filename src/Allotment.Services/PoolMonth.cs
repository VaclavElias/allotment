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

    /// <summary>
    /// What the pool's allotments gave to the plots of another pool in this month: what they took from this
    /// pool, in the currency of the month's amounts, and what that pool was given, in its own.
    /// </summary>
    public (decimal Taken, decimal Given) GivenTo(Pool other)
    {
        ArgumentNullException.ThrowIfNull(other);

        var allotments = Sums.Allotments.Where(allotment => other.Plots.Exists(plot => plot.Id == allotment.PlotId)).ToList();

        return (allotments.Sum(allotment => allotment.Taken), allotments.Sum(allotment => allotment.Given));
    }
}