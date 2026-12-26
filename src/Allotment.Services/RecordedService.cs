using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// What the records of a pool's accounts say really came in and went out, added up month by month: the real
/// side of the plan. The sums are <see cref="Recorded"/>'s; nothing of them is stored.
/// </summary>
public class RecordedService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, RateService rateService)
{
    /// <summary>
    /// Returns what the records of a pool say of the months from one to another, in the pool's currency
    /// unless another is asked for, with the months of its earliest and latest record of all. Null when the
    /// pool is gone or not shared with the user. The amount of an account in another currency is converted
    /// at the rates in use today, and a currency with no rate gives no months and is named in the result.
    /// </summary>
    public async Task<PoolRecorded?> GetPoolAsync(int poolId, Month first, Month last, string? currency = null, CancellationToken token = default)
    {
        if (first > last)
        {
            throw new ArgumentException($"The months asked for run from {first} to {last}. The first month is the last one or one before it.", nameof(last));
        }

        var userId = await currentUser.GetIdAsync();
        var rates = await rateService.GetRatesInUseAsync(token);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pools = await context.Pools.AsNoTracking().VisibleTo(userId).ToListAsync(token);
        var pool = pools.Find(visible => visible.Id == poolId);

        if (pool is null) return null;

        var ofThePool = context.Records.AsNoTracking().VisibleTo(userId).Where(record => record.Account!.PoolId == poolId);
        var firstDay = first.FirstDay;
        var nextMonth = last.AddMonths(1).FirstDay;

        var records = await ofThePool
            .Where(record => record.Date >= firstDay && record.Date < nextMonth)
            .Include(record => record.Account)
            .Include(record => record.Line!)
            .ThenInclude(line => line.Shares)
            .ThenInclude(share => share.Plot)
            .Include(record => record.Shares)
            .ThenInclude(share => share.Plot)
            .AsSplitQuery()
            .ToListAsync(token);

        var earliest = await ofThePool.MinAsync(record => (DateOnly?)record.Date, token);
        var latest = await ofThePool.MaxAsync(record => (DateOnly?)record.Date, token);

        var shownIn = currency ?? pool.Currency;
        var lineNames = records.Select(record => record.Line).OfType<PlannedLine>().Where(line => line.Kind == PlannedLineKind.Income).DistinctBy(line => line.Id).ToDictionary(line => line.Id, line => line.Name);
        var convertedFrom = records.Select(record => record.Account!.Currency).Where(from => from != shownIn).Distinct().Order(StringComparer.Ordinal).ToList();

        // Every share is added up, and of the plots only those of the pools the user sees are named.
        var plots = records
            .SelectMany(record => record.Shares.Select(share => share.Plot).Concat(record.Line?.Shares.Select(share => share.Plot) ?? []))
            .OfType<Plot>()
            .Where(plot => pools.Exists(visible => visible.Id == plot.PoolId))
            .DistinctBy(plot => plot.Id)
            .OrderBy(plot => plot.Id)
            .ToList();

        foreach (var plot in plots)
        {
            plot.Pool = pools.Find(visible => visible.Id == plot.PoolId);
        }

        var months = earliest is { } firstRecord && latest is { } lastRecord ? (Month.Of(firstRecord), Month.Of(lastRecord)) : ((Month First, Month Last)?)null;

        try
        {
            return new PoolRecorded(shownIn, Recorded.ByMonth(records, shownIn, rates.Rates), lineNames, plots, months?.First, months?.Last, rates, convertedFrom);
        }
        catch (MissingRateException missing)
        {
            return new PoolRecorded(shownIn, [], lineNames, plots, months?.First, months?.Last, rates, convertedFrom, missing.Currency);
        }
    }

    /// <summary>
    /// Returns what the records say went out of one plot in the months from one to another, in its pool's
    /// currency, with the months of the earliest and the latest record that touches it. Null when the plot
    /// is gone or not shared with the user. The records are those the user sees, of whichever pool's
    /// account: one that pays a commitment with a share out of the plot, or is given to the plot itself.
    /// </summary>
    public async Task<PlotRecorded?> GetPlotAsync(int plotId, Month first, Month last, CancellationToken token = default)
    {
        if (first > last)
        {
            throw new ArgumentException($"The months asked for run from {first} to {last}. The first month is the last one or one before it.", nameof(last));
        }

        var userId = await currentUser.GetIdAsync();
        var rates = await rateService.GetRatesInUseAsync(token);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var plot = await context.Plots.AsNoTracking().VisibleTo(userId).Include(plot => plot.Pool).SingleOrDefaultAsync(plot => plot.Id == plotId, token);

        if (plot?.Pool is not { } pool) return null;

        var ofThePlot = context.Records.AsNoTracking()
            .VisibleTo(userId)
            .Where(record => (record.Explanation == RecordExplanation.Line && record.Line!.Shares.Any(share => share.PlotId == plotId))
                || (record.Explanation == RecordExplanation.Plots && record.Shares.Any(share => share.PlotId == plotId)));
        var firstDay = first.FirstDay;
        var nextMonth = last.AddMonths(1).FirstDay;

        var records = await ofThePlot
            .Where(record => record.Date >= firstDay && record.Date < nextMonth)
            .Include(record => record.Account)
            .Include(record => record.Line!)
            .ThenInclude(line => line.Shares)
            .Include(record => record.Shares)
            .AsSplitQuery()
            .ToListAsync(token);

        var earliest = await ofThePlot.MinAsync(record => (DateOnly?)record.Date, token);
        var latest = await ofThePlot.MaxAsync(record => (DateOnly?)record.Date, token);
        Month? firstMonth = earliest is { } firstRecord ? Month.Of(firstRecord) : null;
        Month? lastMonth = latest is { } lastRecord ? Month.Of(lastRecord) : null;

        try
        {
            return new PlotRecorded(pool.Currency, Recorded.OfPlot(records, plotId, pool.Currency, rates.Rates), firstMonth, lastMonth);
        }
        catch (MissingRateException missing)
        {
            return new PlotRecorded(pool.Currency, [], firstMonth, lastMonth, missing.Currency);
        }
    }
}