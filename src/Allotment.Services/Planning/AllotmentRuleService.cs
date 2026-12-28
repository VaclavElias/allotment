namespace Allotment.Services;

/// <summary>
/// Reads, creates, changes and deletes the allotment rules of the pools the signed-in user has access to. A
/// rule is changed by the owner and the editors of the pool it takes from, and gives only to a plot the user
/// may change too. Every change says how it ended (D53) and tells once, with the pool the rule takes from and
/// the pool of the plot it gives to (D54).
/// </summary>
public class AllotmentRuleService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes)
{
    /// <summary>
    /// What refuses a second rule that gives a plot what its commitments need: it would give it twice.
    /// </summary>
    public const string SecondNeeds = "The plot already has a rule that gives what its commitments need. Change that one, or pick another kind.";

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
    /// Creates a rule that takes from a pool, after the pool's other rules, and says its id. What cannot be
    /// a rule is refused with the sentence of <see cref="AllotmentRuleInput.Refusal"/>, and a second rule
    /// that gives a plot what its commitments need with <see cref="SecondNeeds"/>. A pool that is gone or
    /// not the user's to change is <see cref="ChangeOutcome.Gone"/>, and so is the plot.
    /// </summary>
    public async Task<ChangeResult> CreateAsync(int poolId, AllotmentRuleInput input, CancellationToken token = default)
    {
        Check(input);

        if (input.PlotId is not { } plotId)
        {
            throw new ArgumentException("A new rule names the plot it gives to.", nameof(input));
        }

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (input.Refusal() is { } refusal) return ChangeResult.Refused(refusal);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return ChangeResult.Gone;

        var plotPoolId = await context.Plots.EditableBy(userId).Where(plot => plot.Id == plotId).Select(plot => (int?)plot.PoolId).SingleOrDefaultAsync(token);

        if (plotPoolId is not { } givenTo) return ChangeResult.Gone;

        if (input.Kind == AllotmentRuleKind.Needs && await HasNeedsAsync(context, plotId, null, token)) return ChangeResult.Refused(SecondNeeds);

        var last = await context.AllotmentRules
            .Where(rule => rule.PoolId == poolId)
            .MaxAsync(rule => (int?)rule.Position, token) ?? 0;

        var rule = new AllotmentRule { PoolId = poolId, Position = last + 1 };
        Set(rule, input, plotId);

        context.AllotmentRules.Add(rule);

        if (!await IsStoredAsync(context, rule, token)) return ChangeResult.Refused(SecondNeeds);

        changes.Notify(DataChange.Plan, new[] { poolId, givenTo });

        return ChangeResult.Made(rule.Id);
    }

    /// <summary>
    /// Changes a rule: its plot, its kind with what the kind asks for, and its months. With no plot named
    /// the rule keeps the one it has, which can be one the user does not see. What cannot be a rule is
    /// refused with a sentence, as a second rule that gives a plot what its commitments need is. A rule that
    /// is as asked already is not written; one that is gone or not the user's to change is
    /// <see cref="ChangeOutcome.Gone"/>, and so is one that would move to a plot the user may not change.
    /// </summary>
    public async Task<ChangeResult> UpdateAsync(int ruleId, AllotmentRuleInput input, CancellationToken token = default)
    {
        Check(input);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (input.Refusal() is { } refusal) return ChangeResult.Refused(refusal);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var rule = await context.AllotmentRules.EditableBy(userId).SingleOrDefaultAsync(rule => rule.Id == ruleId, token);

        if (rule is null) return ChangeResult.Gone;

        var givenBefore = rule.PlotId;
        var plotId = input.PlotId ?? givenBefore;

        if (givenBefore != plotId && !await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == plotId, token)) return ChangeResult.Gone;

        if (input.Kind == AllotmentRuleKind.Needs && await HasNeedsAsync(context, plotId, ruleId, token)) return ChangeResult.Refused(SecondNeeds);

        Set(rule, input, plotId);

        if (context.Entry(rule).State == EntityState.Unchanged) return ChangeResult.Unchanged;

        if (!await IsStoredAsync(context, rule, token)) return ChangeResult.Refused(SecondNeeds);

        // The pool the rule takes from, and the pools of the plot it gave to and of the one it gives to now.
        var plotPoolIds = await context.Plots.Where(plot => plot.Id == givenBefore || plot.Id == plotId).Select(plot => plot.PoolId).ToListAsync(token);

        changes.Notify(DataChange.Plan, plotPoolIds.Append(rule.PoolId));

        return ChangeResult.Stored;
    }

    /// <summary>
    /// Deletes a rule. The statement names it as one the user may change (D55), so a rule that is gone or
    /// not the user's is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> DeleteAsync(int ruleId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var rules = context.AllotmentRules.EditableBy(userId).Where(rule => rule.Id == ruleId);

        // Read before the rule goes: the pools the deletion touches, for the notice alone.
        var place = await rules.Select(rule => new { rule.PoolId, PlotPoolId = rule.Plot!.PoolId }).SingleOrDefaultAsync(token);
        var deleted = await rules.ExecuteDeleteAsync(token);

        if (deleted == 0 || place is null) return ChangeResult.Gone;

        changes.Notify(DataChange.Plan, new[] { place.PoolId, place.PlotPoolId });

        return ChangeResult.Stored;
    }

    // What only the code can get wrong: no input, or a kind there is not. What a user can type wrong is
    // refused with a sentence (AllotmentRuleInput.Refusal).
    private static void Check(AllotmentRuleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!Enum.IsDefined(input.Kind))
        {
            throw new ArgumentException($"'{input.Kind}' is not a kind of rule.", nameof(input));
        }
    }

    // A plot has one rule that gives what its commitments need: a second would give it twice.
    private static Task<bool> HasNeedsAsync(AllotmentDbContext context, int plotId, int? ruleId, CancellationToken token) =>
        context.AllotmentRules.AnyAsync(rule => rule.PlotId == plotId && rule.Kind == AllotmentRuleKind.Needs && rule.Id != ruleId, token);

    // Stores the rule, and says whether it is stored. A second rule that gives a plot what its commitments
    // need, stored by somebody else between the check and this write, meets the index that allows one (D55):
    // the answer is then no, for the caller's sentence, and any other error of the database goes on.
    private static async Task<bool> IsStoredAsync(AllotmentDbContext context, AllotmentRule rule, CancellationToken token)
    {
        try
        {
            await context.SaveChangesAsync(token);

            return true;
        }
        catch (DbUpdateException) when (rule.Kind == AllotmentRuleKind.Needs)
        {
            // A rule that is not stored has no id yet, and is not one of the stored ones.
            var ruleId = context.Entry(rule).State == EntityState.Added ? (int?)null : rule.Id;

            if (!await HasNeedsAsync(context, rule.PlotId, ruleId, token)) throw;

            return false;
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