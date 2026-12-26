using Allotment.Domain.Planning;

namespace Allotment.Services;

/// <summary>
/// Runs the signed-in user's plan forward and gives the months of a pool, of a plot or of all pools together.
/// It loads the plan from everything the user sees, hands it to <see cref="Projection.Run"/>, which does the
/// sums, and picks out what was asked for.
/// </summary>
public class ProjectionService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, RateService rateService, UserSettingsService settingsService, TimeProvider timeProvider)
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
    /// The month it is now, which the months start from when no other is asked for.
    /// </summary>
    public Month CurrentMonth => Month.Of(DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime));

    /// <summary>
    /// Returns a pool's months, from the current month unless another is asked for, or from the pool's first
    /// where that is later. Null when the pool is gone or not shared with the user. A sum that needs the rate
    /// of a currency that has none gives no months, and the result names the currency.
    /// </summary>
    public async Task<PoolProjection?> GetPoolAsync(int poolId, int months = DefaultMonths, Month? from = null, CancellationToken token = default)
    {
        CheckLength(months);

        var plan = await LoadAsync(token);
        var pool = plan.Pools.Find(pool => pool.Id == poolId);

        if (pool is null) return null;

        var first = Later(from ?? CurrentMonth, pool.StartsOn);
        var ofThePool = new List<PoolMonth>(months);

        try
        {
            foreach (var month in Projection.Run(plan.From(first, months)))
            {
                if (month.Pools.FirstOrDefault(projected => projected.PoolId == poolId) is { } sums)
                {
                    ofThePool.Add(new PoolMonth(month.Month, sums));
                }
            }
        }
        catch (MissingRateException missing)
        {
            return new PoolProjection(pool, [], plan.Rates, missing.Currency);
        }

        return new PoolProjection(pool, ofThePool, plan.Rates) { OtherPools = [.. plan.Pools.Where(other => other.Id != poolId)] };
    }

    /// <summary>
    /// Returns a plot's months, from the current month unless another is asked for, or from the first month
    /// of the plot and of its pool where that is later. Null when the plot is gone or not shared with the user.
    /// A sum that needs the rate of a currency that has none gives no months, and the result names the currency.
    /// </summary>
    public async Task<PlotProjection?> GetPlotAsync(int plotId, int months = DefaultMonths, Month? from = null, CancellationToken token = default)
    {
        CheckLength(months);

        var plan = await LoadAsync(token);
        var pool = plan.Pools.Find(pool => pool.Plots.Exists(plot => plot.Id == plotId));
        var plot = pool?.Plots.Find(plot => plot.Id == plotId);

        if (pool is null || plot is null) return null;

        plot.Pool = pool;

        var first = Later(Later(from ?? CurrentMonth, pool.StartsOn), plot.StartsOn);
        var ofThePlot = new List<PlotMonth>(months);

        try
        {
            foreach (var month in Projection.Run(plan.From(first, months)))
            {
                if (month.Pools.SelectMany(projected => projected.Plots).FirstOrDefault(projected => projected.PlotId == plotId) is { } sums)
                {
                    ofThePlot.Add(new PlotMonth(month.Month, sums));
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
        var plan = await LoadAsync(token);
        var pool = plan.Pools.Find(pool => pool.Id == poolId);

        if (pool is null) return null;

        var start = month ?? CurrentMonth;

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

            balances[plot.Id] = before?.Plots.FirstOrDefault(projected => projected.PlotId == plot.Id)?.Balance ?? plot.OpeningBalance;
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

        var userId = await currentUser.GetIdAsync();
        var plan = await LoadAsync(token);
        var pools = InTheUsersOrder(plan.Pools, userId);
        var currency = await SummaryCurrencyAsync(pools, token);
        var rates = plan.Rates.Rates;

        try
        {
            var projected = Projection.Run(plan.From(from ?? CurrentMonth, months));
            var ofAll = new List<OverviewMonth>(projected.Count);

            foreach (var month in projected)
            {
                var sums = OverviewSums.None;

                foreach (var pool in pools)
                {
                    if (month.Pools.FirstOrDefault(projected => projected.PoolId == pool.Id) is not { } ofThePool) continue;

                    sums += OverviewSums.Of(ofThePool).In(rates, pool.Currency, currency);
                }

                ofAll.Add(new OverviewMonth(month.Month, sums));
            }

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

        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pools = await context.Pools.AsNoTracking()
            .VisibleTo(userId)
            .WithMembershipOf(userId)
            .ToListAsync(token);

        return InTheUsersOrder(pools, userId).FirstOrDefault()?.Currency ?? Currencies.Euro;
    }

    // A pool's own months, in its own currency: those its plan has started by.
    private static List<OverviewMonth> OwnMonths(IReadOnlyList<ProjectedMonth> projected, int poolId)
    {
        var months = new List<OverviewMonth>(projected.Count);

        foreach (var month in projected)
        {
            if (month.Pools.FirstOrDefault(pool => pool.PoolId == poolId) is { } ofThePool)
            {
                months.Add(new OverviewMonth(month.Month, OverviewSums.Of(ofThePool)));
            }
        }

        return months;
    }

    private async Task<string> SummaryCurrencyAsync(List<Pool> poolsInOrder, CancellationToken token)
    {
        var settings = await settingsService.GetAsync(token);

        return settings.SummaryCurrency ?? poolsInOrder.FirstOrDefault()?.Currency ?? Currencies.Euro;
    }

    // A shared pool's place is the member's own, so the order is made here and not by the database.
    private static List<Pool> InTheUsersOrder(List<Pool> pools, int userId) => [.. pools.OrderBy(pool => Access.PositionFor(pool, userId)).ThenBy(pool => pool.Id)];

    private static void CheckLength(int months)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(months, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(months, MaxMonths);
    }

    private static Month Later(Month one, Month other) => one > other ? one : other;

    // The plan is everything the user sees, whichever pool is asked for: a rule or a shared commitment ties
    // one pool's months to another's.
    private async Task<LoadedPlan> LoadAsync(CancellationToken token)
    {
        var userId = await currentUser.GetIdAsync();
        var rates = await rateService.GetRatesInUseAsync(token);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pools = await context.Pools.AsNoTracking()
            .VisibleTo(userId)
            .WithMembershipOf(userId)
            .Include(pool => pool.Plots.OrderBy(plot => plot.Position).ThenBy(plot => plot.Id))
            .AsSplitQuery()
            .ToListAsync(token);

        // Every share of a line is loaded, also one in a plot the user does not see: the parts of all of
        // them decide what each comes to.
        var lines = await context.PlannedLines.AsNoTracking()
            .VisibleTo(userId)
            .Include(line => line.Shares)
            .ToListAsync(token);

        var rules = await context.AllotmentRules.AsNoTracking()
            .VisibleTo(userId)
            .ToListAsync(token);

        Access.SetRoles(pools, userId);

        return new LoadedPlan(pools, lines, rules, rates);
    }

    // What was loaded, and the plan the projection takes, made from it for the months asked for.
    private sealed record LoadedPlan(List<Pool> Pools, List<PlannedLine> Lines, List<AllotmentRule> Rules, RatesInUse Rates)
    {
        // The shares are in the order of their plots, as PlannedLineService has them, so a share comes to
        // the same amount here as in the list of lines.
        public Plan From(Month first, int months) => new()
        {
            FirstMonth = first,
            Months = months,
            Pools = [.. Pools.Select(pool => new PlanPool(pool.Id, pool.Currency, pool.StartsOn, pool.OpeningRemainder))],
            Plots = [.. Pools.SelectMany(pool => pool.Plots).Select(plot => new PlanPlot(plot.Id, plot.PoolId, plot.StartsOn, plot.OpeningBalance, plot.Target, plot.TargetMonth))],
            Lines = [.. Lines.Select(line => new PlanLine(line.Id, line.PoolId, line.Kind, new Money(line.Amount, line.Currency), new Schedule(line.StartsOn, line.IntervalMonths, line.EndsOn))
            {
                Shares = [.. line.Shares.OrderBy(share => share.PlotId).Select(share => new PlanShare(share.PlotId, share.Parts))]
            })],
            Rules = [.. Rules.Select(rule => new PlanRule(rule.Id, rule.PoolId, rule.PlotId, rule.Kind, rule.FromMonth)
            {
                Amount = rule is { Amount: { } amount, Currency: { } currency } ? new Money(amount, currency) : null,
                Percentage = rule.Percentage,
                Until = rule.UntilMonth,
                Position = rule.Position
            })],
            Rates = Rates.Rates
        };
    }
}