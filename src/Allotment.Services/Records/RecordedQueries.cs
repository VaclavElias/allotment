namespace Allotment.Services;

/// <summary>
/// What the records of a pool's accounts say really came in and went out, added up month by month: the real
/// side of the plan. The sums are <see cref="Recorded"/>'s; nothing of them is stored.
/// </summary>
public class RecordedQueries(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, RateService rateService)
{
    /// <summary>
    /// Returns what the records of a pool say of the months from one to another, in the pool's currency
    /// unless another is asked for, with the months of its earliest and latest record of all. Null when the
    /// pool is gone or not shared with the user. The amount of an account in another currency is converted
    /// at the rates in use today, and a currency with no rate gives no months and is named in the result.
    /// </summary>
    public async Task<PoolRecorded?> GetPoolAsync(int poolId, Month first, Month last, string? currency = null, CancellationToken token = default)
    {
        CheckMonths(first, last);

        var userId = currentUser.GetId();
        var rates = await rateService.GetRatesInUseAsync(token);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var poolCurrency = await context.Pools.AsNoTracking().VisibleTo(userId).Where(pool => pool.Id == poolId).Select(pool => pool.Currency).SingleOrDefaultAsync(token);

        if (poolCurrency is null) return null;

        var ofThePool = context.Records.AsNoTracking().VisibleTo(userId).Where(record => record.BankAccount!.PoolId == poolId);
        var records = await LoadAsync(ofThePool, first, last, token);
        var (firstMonth, lastMonth) = await MonthsOfAsync(ofThePool, token);

        var shownIn = currency ?? poolCurrency;
        var lineNames = records.Select(record => record.Line).OfType<PlannedLine>().Where(line => line.Kind == PlannedLineKind.Income).DistinctBy(line => line.Id).ToDictionary(line => line.Id, line => line.Name);
        var counted = records.ConvertAll(Counted);
        var convertedFrom = counted.Select(record => record.Amount.Currency).Where(from => from != shownIn).Distinct().Order(StringComparer.Ordinal).ToList();

        // Every share is added up, and of the plots only those of the pools the user sees are named.
        var plotIds = counted.SelectMany(record => record.Shares.Concat(record.Line?.Shares ?? [])).Select(share => share.PlotId).Distinct().ToList();
        var seen = await Summaries.SeenPlotsAsync(context, userId, plotIds, token);
        List<NamedPlot> plots = [.. seen.Values.OrderBy(plot => plot.Id)];

        try
        {
            return new PoolRecorded(shownIn, Recorded.ByMonth(counted, shownIn, rates.Rates), lineNames, plots, firstMonth, lastMonth, rates, convertedFrom);
        }
        catch (MissingRateException missing)
        {
            return new PoolRecorded(shownIn, [], lineNames, plots, firstMonth, lastMonth, rates, convertedFrom, missing.Currency);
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
        CheckMonths(first, last);

        var userId = currentUser.GetId();
        var rates = await rateService.GetRatesInUseAsync(token);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var currency = await context.Plots.AsNoTracking().VisibleTo(userId).Where(plot => plot.Id == plotId).Select(plot => plot.Pool!.Currency).SingleOrDefaultAsync(token);

        if (currency is null) return null;

        var ofThePlot = context.Records.AsNoTracking()
            .VisibleTo(userId)
            .Where(record => (record.Explanation == RecordExplanation.Line && record.Line!.Shares.Any(share => share.PlotId == plotId))
                || (record.Explanation == RecordExplanation.Plots && record.Shares.Any(share => share.PlotId == plotId)));

        var records = await LoadAsync(ofThePlot, first, last, token);
        var (firstMonth, lastMonth) = await MonthsOfAsync(ofThePlot, token);

        try
        {
            return new PlotRecorded(currency, Recorded.OfPlot(records.ConvertAll(Counted), plotId, currency, rates.Rates), firstMonth, lastMonth);
        }
        catch (MissingRateException missing)
        {
            return new PlotRecorded(currency, [], firstMonth, lastMonth, missing.Currency);
        }
    }

    private static void CheckMonths(Month first, Month last)
    {
        if (first > last)
        {
            throw new ArgumentException($"The months asked for run from {first} to {last}. The first month is the last one or one before it.", nameof(last));
        }
    }

    // The records of some months with all that the sums need of each: its account, for the currency, its
    // line with every share of it, and its own shares. They are loaded here and nowhere else, so that
    // Counted below can rely on each of them.
    private static async Task<List<Record>> LoadAsync(IQueryable<Record> records, Month first, Month last, CancellationToken token)
    {
        var firstDay = first.FirstDay;
        var nextMonth = last.AddMonths(1).FirstDay;

        return await records
            .Where(record => record.Date >= firstDay && record.Date < nextMonth)
            .Include(record => record.BankAccount)
            .Include(record => record.Line!)
            .ThenInclude(line => line.Shares)
            .Include(record => record.Shares)
            .AsSplitQuery()
            .ToListAsync(token);
    }

    // A record as the sums take it. Its account was loaded with it (LoadAsync).
    private static CountedRecord Counted(Record record)
    {
        if (record.BankAccount is not { } account)
        {
            throw new InvalidOperationException($"The record {record.Id} was loaded without its account, which says the currency of its amount. Load the records for the sums with RecordedQueries.LoadAsync.");
        }

        return new CountedRecord(record.Date, new Money(record.Amount, account.Currency), record.Explanation)
        {
            Line = record.Line is { } line ? new CountedLine(line.Id, line.Kind, [.. line.Shares.Select(share => new PlotShare(share.PlotId, share.Parts))]) : null,
            Shares = [.. record.Shares.Select(share => new PlotShare(share.PlotId, share.Parts))]
        };
    }

    // The months of the earliest and of the latest of the records, of all there are; none where there is no record.
    private static async Task<(Month? First, Month? Last)> MonthsOfAsync(IQueryable<Record> records, CancellationToken token)
    {
        var earliest = await records.MinAsync(record => (DateOnly?)record.Date, token);
        var latest = await records.MaxAsync(record => (DateOnly?)record.Date, token);

        return (earliest is { } firstDay ? Month.Of(firstDay) : null, latest is { } lastDay ? Month.Of(lastDay) : null);
    }
}