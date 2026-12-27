namespace Allotment.Services;

/// <summary>
/// Reads, creates, changes and deletes the allotment rules of the pools the signed-in user has access to. A
/// rule is changed by the owner and the editors of the pool it takes from, and gives only to a plot the user
/// may change too.
/// </summary>
public class AllotmentRuleService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes)
{
    /// <summary>
    /// Returns the rules that take from a pool the user has access to, and the rules of other pools that give
    /// to one of its plots, in their order. Each has its pool and what it gives where the user has access to
    /// that pool, and its plot where the user sees the plot.
    /// </summary>
    public async Task<List<RuleSummary>> GetPoolRulesAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.VisibleTo(userId).AnyAsync(pool => pool.Id == poolId, token)) return [];

        return await LoadAsync(context, userId, rules => rules.Where(rule => rule.PoolId == poolId || rule.Plot!.PoolId == poolId), token);
    }

    /// <summary>
    /// Returns the rules that give to a plot the user has access to, in their order.
    /// </summary>
    public async Task<List<RuleSummary>> GetPlotRulesAsync(int plotId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Plots.VisibleTo(userId).AnyAsync(plot => plot.Id == plotId, token)) return [];

        return await LoadAsync(context, userId, rules => rules.Where(rule => rule.PlotId == plotId), token);
    }

    /// <summary>
    /// Creates a rule that takes from a pool, after the pool's other rules. Returns null when the pool is gone
    /// or not the user's to change, or when the plot is.
    /// </summary>
    public async Task<AllotmentRule?> CreateAsync(int poolId, AllotmentRuleInput input, CancellationToken token = default)
    {
        Check(input);

        if (input.PlotId is not { } plotId)
        {
            throw new ArgumentException("A new rule names the plot it gives to.", nameof(input));
        }

        var userId = currentUser.GetIdForCreating();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return null;

        if (!await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == plotId, token)) return null;

        await CheckNeedsAsync(context, input.Kind, plotId, null, token);

        var last = await context.AllotmentRules
            .Where(rule => rule.PoolId == poolId)
            .MaxAsync(rule => (int?)rule.Position, token) ?? 0;

        var rule = new AllotmentRule { PoolId = poolId, Position = last + 1 };
        Set(rule, input, plotId);

        context.AllotmentRules.Add(rule);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan);

        return rule;
    }

    /// <summary>
    /// Changes a rule: its plot, its kind with what the kind asks for, and its months. A rule that is gone or
    /// not the user's to change is left alone, and so is one that would move to a plot the user may not change.
    /// With no plot named the rule keeps the one it has, which can be one the user does not see.
    /// </summary>
    public async Task UpdateAsync(int ruleId, AllotmentRuleInput input, CancellationToken token = default)
    {
        Check(input);

        if (currentUser.GetIdForWriting() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var rule = await context.AllotmentRules.EditableBy(userId).SingleOrDefaultAsync(rule => rule.Id == ruleId, token);

        if (rule is null) return;

        var plotId = input.PlotId ?? rule.PlotId;

        if (rule.PlotId != plotId && !await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == plotId, token)) return;

        await CheckNeedsAsync(context, input.Kind, plotId, ruleId, token);

        Set(rule, input, plotId);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan);
    }

    /// <summary>
    /// Deletes a rule. One that is gone or not the user's to change is left alone.
    /// </summary>
    public async Task DeleteAsync(int ruleId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var deleted = await context.AllotmentRules.EditableBy(userId).Where(rule => rule.Id == ruleId).ExecuteDeleteAsync(token);

        if (deleted > 0) changes.Notify(DataChange.Plan);
    }

    // What a rule must hold to, by its kind.
    private static void Check(AllotmentRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!Enum.IsDefined(input.Kind))
        {
            throw new ArgumentException($"'{input.Kind}' is not a kind of rule.", nameof(input));
        }

        if (input.Kind == AllotmentRuleKind.Fixed)
        {
            if (input.Amount is not > 0)
            {
                throw new ArgumentException("A fixed rule gives an amount above zero each month.", nameof(input));
            }

            if (!Currencies.IsKnown(input.Currency))
            {
                throw new ArgumentException($"'{input.Currency}' is not a currency Allotment offers. Use one of Currencies.Codes.", nameof(input));
            }
        }

        if (input.Kind == AllotmentRuleKind.Percentage && input.Percentage is not (> 0 and <= 100))
        {
            throw new ArgumentException("A percentage rule gives more than 0 and at most 100 per cent of the month's income.", nameof(input));
        }

        if (input.UntilMonth < input.FromMonth)
        {
            throw new ArgumentException("A rule's last month is not before its first.", nameof(input));
        }
    }

    // A plot has one rule that gives what its commitments need: a second would give it twice.
    private static async Task CheckNeedsAsync(AllotmentDbContext context, AllotmentRuleKind kind, int plotId, int? ruleId, CancellationToken token)
    {
        if (kind != AllotmentRuleKind.Needs) return;

        if (await context.AllotmentRules.AnyAsync(rule => rule.PlotId == plotId && rule.Kind == AllotmentRuleKind.Needs && rule.Id != ruleId, token))
        {
            throw new ArgumentException("The plot already has a rule that gives what its commitments need. Change that one, or pick another kind.", nameof(kind));
        }
    }

    // Takes of the input what the kind asks for, and leaves the rest empty, as the table wants it.
    private static void Set(AllotmentRule rule, AllotmentRuleInput input, int plotId)
    {
        var isFixed = input.Kind == AllotmentRuleKind.Fixed;

        rule.PlotId = plotId;
        rule.Kind = input.Kind;
        rule.Amount = isFixed && input.Amount is { } amount && input.Currency is { } currency ? Currencies.Round(amount, currency) : null;
        rule.Currency = isFixed ? input.Currency : null;
        rule.Percentage = input.Kind == AllotmentRuleKind.Percentage ? input.Percentage : null;
        rule.FromMonth = input.FromMonth;
        rule.UntilMonth = input.UntilMonth;
    }

    // The rules come alone, and what the user sees of each is said by Summaries: a rule of another pool that
    // gives to a plot of the user's comes without that pool and without its formula, and a rule that gives
    // to a plot the user does not see without the plot.
    private static async Task<List<RuleSummary>> LoadAsync(AllotmentDbContext context, int userId, Func<IQueryable<AllotmentRule>, IQueryable<AllotmentRule>> filter, CancellationToken token)
    {
        var rules = await filter(context.AllotmentRules.AsNoTracking().VisibleTo(userId))
            .OrderBy(rule => rule.PoolId)
            .ThenBy(rule => rule.Position)
            .ThenBy(rule => rule.Id)
            .ToListAsync(token);

        var seenPlots = await Summaries.SeenPlotsAsync(context, userId, [.. rules.Select(rule => rule.PlotId).Distinct()], token);
        var seenPools = await Summaries.SeenPoolsAsync(context, userId, [.. rules.Select(rule => rule.PoolId).Concat(seenPlots.Values.Select(plot => plot.PoolId)).Distinct()], token);

        return [.. rules.Select(rule => Summaries.Of(rule, seenPools, seenPlots))];
    }
}