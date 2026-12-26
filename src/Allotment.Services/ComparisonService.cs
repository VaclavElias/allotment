using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// The plan of a pool set beside the records of its accounts (D46). The plan is the one that stands today,
/// worked out by <see cref="ProjectionService"/>, the records are added up by <see cref="RecordedService"/>, and
/// the incomes are named by <see cref="PlannedLineService"/>:
/// nothing of either is changed, and nothing is stored.
/// </summary>
public class ComparisonService(ProjectionService projectionService, RecordedService recordedService, PlannedLineService lineService)
{
    /// <summary>
    /// Returns a year of a pool, month by month, in the pool's currency unless another is asked for. Null
    /// when the pool is gone or not shared with the user. A month before the plan starts has the records
    /// alone, and a currency with no rate gives no months and is named in the result.
    /// </summary>
    public async Task<PoolComparison?> GetPoolAsync(int poolId, int year, string? currency = null, CancellationToken token = default)
    {
        var first = new Month(year, 1);
        var last = new Month(year, 12);

        var projection = await projectionService.GetPoolAsync(poolId, 12, first, token);
        var recorded = await recordedService.GetPoolAsync(poolId, first, last, currency, token);

        if (projection is null || recorded is null) return null;

        var planned = projection.In(recorded.Currency);
        var now = projectionService.CurrentMonth;

        if ((planned.MissingRate ?? recorded.MissingRate) is { } missingRate)
        {
            return new PoolComparison(projection.Pool, recorded.Currency, year, [], now, recorded, new Dictionary<int, string>(), missingRate);
        }

        var months = Compared.ByMonth(
            first,
            last,
            [.. projection.Pool.Plots.Select(plot => plot.Id)],
            planned.Months.ToDictionary(month => month.Month, month => month.Sums),
            recorded.Months);

        var lines = await lineService.GetPoolLinesAsync(poolId, token);
        var incomeNames = lines.Where(line => line.Kind == PlannedLineKind.Income && line.PoolId == poolId).ToDictionary(line => line.Id, line => line.Name);

        return new PoolComparison(projection.Pool, recorded.Currency, year, months, now, recorded, incomeNames);
    }

    /// <summary>
    /// Returns a year of a plot, month by month, in its pool's currency: what its commitments said and what
    /// the records say went out of it, commitment by commitment. Null when the plot is gone or not shared
    /// with the user. A month before the plot starts has the records alone, and a currency with no rate
    /// gives no months and is named in the result.
    /// </summary>
    public async Task<PlotComparison?> GetPlotAsync(int plotId, int year, CancellationToken token = default)
    {
        var first = new Month(year, 1);
        var last = new Month(year, 12);

        var projection = await projectionService.GetPlotAsync(plotId, 12, first, token);
        var recorded = await recordedService.GetPlotAsync(plotId, first, last, token);

        if (projection is null || recorded is null) return null;

        var now = projectionService.CurrentMonth;

        if ((projection.MissingRate ?? recorded.MissingRate) is { } missingRate)
        {
            return new PlotComparison(projection.Plot, recorded.Currency, year, [], now, recorded.First, recorded.Last, new Dictionary<int, string>(), missingRate);
        }

        var months = Compared.PlotByMonth(first, last, projection.Months.ToDictionary(month => month.Month, month => month.Sums), recorded.Months);
        var lines = await lineService.GetPlotLinesAsync(plotId, token);

        return new PlotComparison(projection.Plot, recorded.Currency, year, months, now, recorded.First, recorded.Last, lines.ToDictionary(line => line.Id, line => line.Name));
    }
}