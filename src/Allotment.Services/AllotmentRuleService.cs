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
    /// to one of its plots, in their order. Each has its plot with the plot's pool, and its own pool where
    /// the user has access to it.
    /// </summary>
    public async Task<List<AllotmentRule>> GetPoolRulesAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.VisibleTo(userId).AnyAsync(pool => pool.Id == poolId, token)) return [];

        return await LoadAsync(context, userId, rules => rules.Where(rule => rule.PoolId == poolId || rule.Plot!.PoolId == poolId), token);
    }

    /// <summary>
    /// Returns the rules that give to a plot the user has access to, in their order.
    /// </summary>
    public async Task<List<AllotmentRule>> GetPlotRulesAsync(int plotId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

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

        var userId = await currentUser.GetIdForCreatingAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return null;

        if (!await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == input.PlotId, token)) return null;

        await CheckNeedsAsync(context, input, null, token);

        var last = await context.AllotmentRules
            .Where(rule => rule.PoolId == poolId)
            .MaxAsync(rule => (int?)rule.Position, token) ?? 0;

        var rule = new AllotmentRule { PoolId = poolId, Position = last + 1 };
        Set(rule, input);

        context.AllotmentRules.Add(rule);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan);

        return rule;
    }

    /// <summary>
    /// Changes a rule: its plot, its kind with what the kind asks for, and its months. A rule that is gone or
    /// not the user's to change is left alone, and so is one that would move to a plot the user may not change.
    /// </summary>
    public async Task UpdateAsync(int ruleId, AllotmentRuleInput input, CancellationToken token = default)
    {
        Check(input);

        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var rule = await context.AllotmentRules.EditableBy(userId).SingleOrDefaultAsync(rule => rule.Id == ruleId, token);

        if (rule is null) return;

        if (rule.PlotId != input.PlotId && !await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == input.PlotId, token)) return;

        await CheckNeedsAsync(context, input, ruleId, token);

        Set(rule, input);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan);
    }

    /// <summary>
    /// Deletes a rule. One that is gone or not the user's to change is left alone.
    /// </summary>
    public async Task DeleteAsync(int ruleId, CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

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
    private static async Task CheckNeedsAsync(AllotmentDbContext context, AllotmentRuleInput input, int? ruleId, CancellationToken token)
    {
        if (input.Kind != AllotmentRuleKind.Needs) return;

        if (await context.AllotmentRules.AnyAsync(rule => rule.PlotId == input.PlotId && rule.Kind == AllotmentRuleKind.Needs && rule.Id != ruleId, token))
        {
            throw new ArgumentException("The plot already has a rule that gives what its commitments need. Change that one, or pick another kind.", nameof(input));
        }
    }

    // Takes of the input what the kind asks for, and leaves the rest empty, as the table wants it.
    private static void Set(AllotmentRule rule, AllotmentRuleInput input)
    {
        var isFixed = input.Kind == AllotmentRuleKind.Fixed;

        rule.PlotId = input.PlotId;
        rule.Kind = input.Kind;
        rule.Amount = isFixed && input.Amount is { } amount && input.Currency is { } currency ? Currencies.Round(amount, currency) : null;
        rule.Currency = isFixed ? input.Currency : null;
        rule.Percentage = input.Kind == AllotmentRuleKind.Percentage ? input.Percentage : null;
        rule.FromMonth = input.FromMonth;
        rule.UntilMonth = input.UntilMonth;
    }

    // A rule of another pool that gives to a plot of the user's comes without its pool, which the user may
    // have no access to.
    private static async Task<List<AllotmentRule>> LoadAsync(AllotmentDbContext context, int userId, Func<IQueryable<AllotmentRule>, IQueryable<AllotmentRule>> filter, CancellationToken token)
    {
        var visiblePoolIds = await context.Pools.VisibleTo(userId).Select(pool => pool.Id).ToListAsync(token);

        var rules = await filter(context.AllotmentRules.AsNoTracking().VisibleTo(userId))
            .Include(rule => rule.Pool)
            .Include(rule => rule.Plot)
            .ThenInclude(plot => plot!.Pool)
            .OrderBy(rule => rule.PoolId)
            .ThenBy(rule => rule.Position)
            .ThenBy(rule => rule.Id)
            .ToListAsync(token);

        foreach (var rule in rules)
        {
            if (!visiblePoolIds.Contains(rule.PoolId))
            {
                rule.Pool = null;
            }

            if (rule.Plot is { } plot && !visiblePoolIds.Contains(plot.PoolId))
            {
                plot.Pool = null;
            }
        }

        return rules;
    }
}