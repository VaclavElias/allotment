namespace Allotment.Services;

/// <summary>
/// Runs the plan forward for the signed-in user and gives the months of a pool, of a plot or of all pools
/// together. It reads the plan the months depend on (<see cref="LoadedPlan"/>), hands it to
/// <see cref="Projection.Run"/>, which does the sums, and picks out what was asked for, as the user may see
/// it: everyone gets the same sums at the same rates, and each the names of the pools they have access to.
/// </summary>
public class ProjectionQueries(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, RateService rateService, UserSettingsService settingsService, Today today)
{
    /// <summary>
    /// How many months are given when nothing else is asked for: a year.
    /// </summary>
    public const int DefaultMonths = 12;

    /// <summary>
    /// The most months that can be asked for: ten years.
    /// </summary>
    public const int MaxMonths = 120;

    /// <summary>
    /// Returns a pool's months, from the current month unless another is asked for, or from the pool's first
    /// where that is later. Null when the pool is gone or not shared with the user. A sum that needs the rate
    /// of a currency that has none gives no months, and the result names the currency.
    /// </summary>
    public async Task<PoolProjection?> GetPoolAsync(int poolId, int months = DefaultMonths, Month? from = null, CancellationToken token = default)
    {
        CheckLength(months);

        var plan = await LoadAsync(pools => pools.Where(pool => pool.Id == poolId), token);
        var pool = plan.Seen.Find(pool => pool.Id == poolId);

        if (pool is null) return null;

        var first = Later(from ?? today.Month, pool.StartsOn);
        var ofThePool = new List<Monthly<ProjectedPool>>(months);

        try
        {
            foreach (var month in Projection.Run(plan.From(first, months)))
            {
                if (month.Pools.FirstOrDefault(projected => projected.PoolId == poolId) is { } sums)
                {
                    ofThePool.Add(new Monthly<ProjectedPool>(month.Month, sums.SeenWith(plan.SeenIds)));
                }
            }
        }
        catch (MissingRateException missing)
        {
            return new PoolProjection(pool, [], plan.Rates, missing.Currency);
        }

        return new PoolProjection(pool, ofThePool, plan.Rates) { OtherPools = [.. plan.Seen.Where(other => other.Id != poolId).Select(other => other.Named)] };
    }

    /// <summary>
    /// Returns a plot's months, from the current month unless another is asked for, or from the first month
    /// of the plot and of its pool where that is later. Null when the plot is gone or not shared with the user.
    /// A sum that needs the rate of a currency that has none gives no months, and the result names the currency.
    /// </summary>
    public Task<PlotProjection?> GetPlotAsync(int plotId, int months = DefaultMonths, Month? from = null, CancellationToken token = default)
    {
        CheckLength(months);

        return GetPlotAsync(plotId, (_, _) => months, from, token);
    }

    /// <summary>
    /// Returns a plot's months from the current month, as its page shows them: a year, or as far as the month
    /// the plot's target is to be reached in where that is later, and no further than <see cref="MaxMonths"/>.
    /// Null when the plot is gone or not shared with the user.
    /// </summary>
    public Task<PlotProjection?> GetPlotToTargetAsync(int plotId, CancellationToken token = default) =>
        GetPlotAsync(plotId, (plot, now) => Math.Clamp(plot.TargetMonth is { } target ? now.MonthsUntil(target) + 1 : 0, DefaultMonths, MaxMonths), null, token);

    // A plot's months, as many as the plot and the month they start from say. The month it is now is asked
    // for once: the months start in the one their number was counted from.
    private async Task<PlotProjection?> GetPlotAsync(int plotId, Func<PlotSummary, Month, int> length, Month? from, CancellationToken token)
    {
        var plan = await LoadAsync(pools => pools.Where(pool => pool.Plots.Any(plot => plot.Id == plotId)), token);
        var pool = plan.Seen.Find(pool => pool.Plots.Any(plot => plot.Id == plotId));
        var plot = pool?.Plots.FirstOrDefault(plot => plot.Id == plotId);

        if (pool is null || plot is null) return null;

        var now = from ?? today.Month;
        var months = length(plot, now);
        var first = Later(Later(now, pool.StartsOn), plot.StartsOn);
        var ofThePlot = new List<Monthly<ProjectedPlot>>(months);

        try
        {
            foreach (var month in Projection.Run(plan.From(first, months)))
            {
                if (month.Pools.FirstOrDefault(projected => projected.PoolId == pool.Id)?.Of(plotId) is { } sums)
                {
                    ofThePlot.Add(new Monthly<ProjectedPlot>(month.Month, sums.SeenWith(plan.SeenIds)));
                }
            }
        }
        catch (MissingRateException missing)
        {
            return new PlotProjection(plot, [], missing.Currency);
        }

        return new PlotProjection(plot, ofThePlot);
    }

    /// <summary>
    /// Returns what the plan says a pool has unallotted and what each of its plots holds at the start of a
    /// month, the current one unless another is asked for: what "Start again" shows for the user to correct.
    /// A plot that starts after that month is left out. Null when the pool is gone or not shared with the user.
    /// A sum that needs the rate of a currency that has none gives what the plan opens with, and the result
    /// names the currency.
    /// </summary>
    public async Task<PoolStanding?> GetStandingAsync(int poolId, Month? month = null, CancellationToken token = default)
    {
        var plan = await LoadAsync(pools => pools.Where(pool => pool.Id == poolId), token);
        var pool = plan.Seen.Find(pool => pool.Id == poolId);

        if (pool is null) return null;

        var start = month ?? today.Month;

        // A pool that started before the month holds what the month before left; otherwise what it opens with.
        ProjectedPool? before = null;
        string? missingRate = null;

        try
        {
            if (pool.StartsOn < start)
            {
                before = Projection.Run(plan.From(start.AddMonths(-1), 1)).SelectMany(projected => projected.Pools).FirstOrDefault(projected => projected.PoolId == poolId);
            }
        }
        catch (MissingRateException missing)
        {
            missingRate = missing.Currency;
        }

        var balances = new Dictionary<int, decimal>();

        foreach (var plot in pool.Plots)
        {
            if (plot.StartsOn > start) continue;

            balances[plot.Id] = before?.Of(plot.Id)?.Balance ?? plot.OpeningBalance;
        }

        return new PoolStanding(start, before?.Remainder ?? pool.OpeningRemainder, balances, missingRate);
    }

    /// <summary>
    /// Returns every pool the user sees with the sums of the first month, the current one unless another is
    /// asked for, and the months from it of all of them added up in the summary currency. A pool whose plan
    /// starts later has no sums until it does. A sum that needs the rate of a currency that has none gives the
    /// pools without sums, and the result names the currency.
    /// </summary>
    public async Task<OverviewProjection> GetOverviewAsync(int months = DefaultMonths, Month? from = null, CancellationToken token = default)
    {
        CheckLength(months);

        // Every pool the user sees, with the pools those are tied to.
        var plan = await LoadAsync(pools => pools, token);
        var pools = plan.Seen;
        var settings = await settingsService.GetAsync(token);
        var currency = settings.SummaryCurrency ?? pools.FirstOrDefault()?.Currency ?? Currencies.Euro;
        var rates = plan.Rates.Rates;

        try
        {
            var projected = Projection.Run(plan.From(from ?? today.Month, months));
            // Each month of all the pools together, in the summary currency. A pool has no part in a month its plan has not started by.
            var ofAll = new List<Monthly<OverviewSums>>(projected.Count);

            foreach (var month in projected)
            {
                var sums = OverviewSums.None;

                foreach (var pool in pools)
                {
                    if (month.Pools.FirstOrDefault(projected => projected.PoolId == pool.Id) is not { } ofThePool) continue;

                    sums += OverviewSums.Of(ofThePool).In(rates, pool.Currency, currency);
                }

                ofAll.Add(new Monthly<OverviewSums>(month.Month, sums));
            }

            // Each pool's own sums of the first month, in its own currency and in the summary currency.
            var first = projected.Count > 0 ? projected[0] : null;

            return new OverviewProjection(currency, [.. pools.Select(pool =>
            {
                var ownMonths = OwnMonths(projected, pool.Id);

                if (first?.Pools.FirstOrDefault(projected => projected.PoolId == pool.Id) is not { } ofThePool) return new OverviewPool(pool, null, null) { Months = ownMonths };

                var own = OverviewSums.Of(ofThePool);

                return new OverviewPool(pool, own, own.In(rates, pool.Currency, currency)) { Months = ownMonths };
            })], ofAll, plan.Rates);
        }
        catch (MissingRateException missing)
        {
            // A currency has no rate: the pools come without sums, and the answer names the currency.
            return new OverviewProjection(currency, [.. pools.Select(pool => new OverviewPool(pool, null, null))], [], plan.Rates, missing.Currency);
        }
    }

    /// <summary>
    /// Returns the currency the totals across pools are in: the one the user picked, and until then that of
    /// the user's first pool, or the euro for a user with no pool.
    /// </summary>
    public async Task<string> GetSummaryCurrencyAsync(CancellationToken token = default)
    {
        var settings = await settingsService.GetAsync(token);

        if (settings.SummaryCurrency is { } picked) return picked;

        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pools = await context.Pools.AsNoTracking()
            .VisibleTo(userId)
            .WithMembershipOf(userId)
            .ToListAsync(token);

        return Access.InTheUsersOrder(pools, userId).FirstOrDefault()?.Currency ?? Currencies.Euro;
    }

    // A pool's own months, in its own currency: those its plan has started by.
    private static List<Monthly<OverviewSums>> OwnMonths(IReadOnlyList<ProjectedMonth> projected, int poolId)
    {
        var months = new List<Monthly<OverviewSums>>(projected.Count);

        foreach (var month in projected)
        {
            if (month.Pools.FirstOrDefault(pool => pool.PoolId == poolId) is { } ofThePool)
            {
                months.Add(new Monthly<OverviewSums>(month.Month, OverviewSums.Of(ofThePool)));
            }
        }

        return months;
    }

    private static void CheckLength(int months)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(months, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(months, MaxMonths);
    }

    private static Month Later(Month one, Month other) => one > other ? one : other;

    // The plan of the pools asked for, which are picked among those the user has access to, at the user's rates.
    private async Task<LoadedPlan> LoadAsync(Func<IQueryable<Pool>, IQueryable<Pool>> asked, CancellationToken token)
    {
        var userId = currentUser.GetId();
        var rates = await rateService.GetRatesInUseAsync(token);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        return await LoadedPlan.ReadAsync(context, userId, rates, asked, token);
    }
}