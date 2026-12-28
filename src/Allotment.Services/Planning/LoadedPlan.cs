namespace Allotment.Services;

/// <summary>
/// The plan a sum is worked out over (D66): the pools that were asked for and every pool their months depend
/// on, however far, with the lines and the rules of all of them, whoever asks. Two pools are tied where a
/// rule of one gives to a plot of the other, or a commitment of one goes out of a plot of the other. A pool
/// that is tied to none of them is not read, so neither its name nor a rate it lacks can reach the page.
/// <para>
/// This reads the plan of a pool the signed-in user has no access to, which <see cref="Access"/> keeps every
/// other query from but the one that asks such a plot's currency (<see cref="RecordedQueries"/>): a member's months would otherwise leave out what such a pool gives and
/// takes, and differ from the owner's at the same rates. Nothing read here is handed on as it is:
/// <see cref="Seen"/> holds the pools the user has access to, and a month is cut to them before it leaves
/// (<c>ProjectedPool.SeenWith</c>).
/// </para>
/// </summary>
internal sealed class LoadedPlan
{
    private readonly List<Pool> _pools;
    private readonly List<PlannedLine> _lines;
    private readonly List<AllotmentRule> _rules;
    private readonly Dictionary<int, string> _currencyOfPlot;

    private LoadedPlan(List<Pool> pools, List<PlannedLine> lines, List<AllotmentRule> rules, RatesInUse rates, int userId)
    {
        _pools = pools;
        _lines = lines;
        _rules = rules;
        _currencyOfPlot = pools.SelectMany(pool => pool.Plots.Select(plot => (plot.Id, pool.Currency))).ToDictionary(plot => plot.Id, plot => plot.Currency);

        Rates = rates;
        Seen = [.. Access.InTheUsersOrder(pools.Where(pool => PoolAccess.Sees(pool, userId)), userId).Select(pool => Summaries.Of(pool, userId))];
        SeenIds = [.. Seen.Select(pool => pool.Id)];
    }

    /// <summary>
    /// The rates of whoever looks, which the sums are worked out with (D31).
    /// </summary>
    internal RatesInUse Rates { get; }

    /// <summary>
    /// The pools of the plan that the user has access to, in the user's order and as a page is handed them.
    /// </summary>
    internal List<PoolSummary> Seen { get; }

    /// <summary>
    /// The ids of those pools: an allotment's other end is named where it is one of them.
    /// </summary>
    internal HashSet<int> SeenIds { get; }

    /// <summary>
    /// Reads the plan of the pools that are asked for, which are picked among those the user has access to,
    /// so a pool that is gone or not shared with the user gives a plan with nothing in it.
    /// </summary>
    internal static async Task<LoadedPlan> ReadAsync(AllotmentDbContext context, int userId, RatesInUse rates, Func<IQueryable<Pool>, IQueryable<Pool>> asked, CancellationToken token)
    {
        var askedIds = await asked(context.Pools.AsNoTracking().VisibleTo(userId)).Select(pool => pool.Id).ToListAsync(token);

        if (askedIds.Count == 0) return new LoadedPlan([], [], [], rates, userId);

        var poolIds = await TiedToAsync(context, askedIds, token);

        var pools = await context.Pools.AsNoTracking()
            .Where(pool => poolIds.Contains(pool.Id))
            .WithMembershipOf(userId)
            .Include(pool => pool.Plots.OrderBy(plot => plot.Position).ThenBy(plot => plot.Id))
            .AsSplitQuery()
            .ToListAsync(token);

        var lines = await context.PlannedLines.AsNoTracking()
            .Where(line => poolIds.Contains(line.PoolId))
            .Include(line => line.Shares)
            .ToListAsync(token);

        var rules = await context.AllotmentRules.AsNoTracking()
            .Where(rule => poolIds.Contains(rule.PoolId))
            .ToListAsync(token);

        return new LoadedPlan(pools, lines, rules, rates, userId);
    }

    /// <summary>
    /// The plan the projection takes, for the months asked for. A share comes with the currency of its
    /// plot's pool, which is among the pools read: a commitment ties its pool to those of its plots. A plot
    /// that a line was given to after the pools were read is not among them, and is taken to be in the
    /// line's currency until the next read.
    /// </summary>
    internal Plan From(Month first, int months) => new()
    {
        FirstMonth = first,
        Months = months,
        Pools = [.. _pools.Select(pool => new PlanPool(pool.Id, pool.Currency, pool.StartsOn, pool.OpeningRemainder))],
        Plots = [.. _pools.SelectMany(pool => pool.Plots).Select(plot => new PlanPlot(plot.Id, plot.PoolId, plot.StartsOn, plot.OpeningBalance, plot.Target, plot.TargetMonth))],
        Lines = [.. _lines.Select(line => new PlanLine(line.Id, line.PoolId, line.Kind, new Money(line.Amount, line.Currency), new Schedule(line.StartsOn, line.IntervalMonths, line.EndsOn))
        {
            Shares = [.. line.Shares.Select(share => new PlotShare(share.PlotId, _currencyOfPlot.GetValueOrDefault(share.PlotId, line.Currency), share.Parts))]
        })],
        Rules = [.. _rules.Select(rule => new PlanRule(rule.Id, rule.PoolId, rule.PlotId, rule.Kind, rule.FromMonth)
        {
            Amount = rule is { Amount: { } amount, Currency: { } currency } ? new Money(amount, currency) : null,
            Percentage = rule.Percentage,
            Until = rule.UntilMonth,
            Position = rule.Position
        })],
        Rates = Rates.Rates
    };

    // The pools asked for and those tied to them, however far. Each question is one step further away, and
    // the one that reaches no pool that is new is the last: a pool that is tied to nothing costs one.
    private static async Task<List<int>> TiedToAsync(AllotmentDbContext context, List<int> askedIds, CancellationToken token)
    {
        var tied = new HashSet<int>(askedIds);
        var reached = askedIds;

        while (reached.Count > 0)
        {
            var from = reached;

            var byRules = context.AllotmentRules.AsNoTracking()
                .Select(rule => new { One = rule.PoolId, Other = rule.Plot!.PoolId })
                .Where(tie => tie.One != tie.Other && (from.Contains(tie.One) || from.Contains(tie.Other)));

            var byCommitments = context.PlannedLineShares.AsNoTracking()
                .Select(share => new { One = share.Line!.PoolId, Other = share.Plot!.PoolId })
                .Where(tie => tie.One != tie.Other && (from.Contains(tie.One) || from.Contains(tie.Other)));

            var ties = await byRules.Union(byCommitments).ToListAsync(token);

            reached = [.. ties.SelectMany(tie => new[] { tie.One, tie.Other }).Distinct().Where(poolId => !tied.Contains(poolId))];
            tied.UnionWith(reached);
        }

        return [.. tied];
    }
}