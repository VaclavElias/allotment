namespace Allotment.Services;

/// <summary>
/// Reads, creates, changes and deletes the record rules of the pools the signed-in user has access to (D45),
/// and runs them over the records nobody said anything of when a rule is made or given other words. A rule's
/// text is one phrase or several with commas between them. A rule is changed by the owner and the editors of
/// its pool, and every change says how it ended (D53). What is read is a read model, which says where a rule
/// leads as far as the user sees it (D66). How a rule is joined and run is <see cref="RecordRules"/>'.
/// </summary>
public class RecordRuleService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes)
{
    /// <summary>
    /// Returns the rules of a pool the user has access to as its Rules tab shows them, read in one go: the
    /// rules by their text, each with the line or the plot it leads to and with how many of the pool's
    /// records it finds that are explained as it says, whoever said so, and the ties among them, two rules
    /// that find one record by phrases as long and lead to different places. A plot of a pool the user has
    /// no access to is not named: the rule says that it leads elsewhere.
    /// </summary>
    public async Task<RecordRuleList> GetPoolRulesAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var rules = await RulesOfAsync(context, userId, poolId, token);

        if (rules.Count == 0) return RecordRuleList.Empty;

        var records = await context.Records.AsNoTracking()
            .VisibleTo(userId)
            .Where(record => record.BankAccount!.PoolId == poolId)
            .Select(record => new { record.Description, record.Amount, record.Explanation, record.PlannedLineId, PlotIds = record.Shares.Select(share => share.PlotId).ToList() })
            .ToListAsync(token);

        var seen = await Summaries.SeenPlotsAsync(context, userId, [.. rules.Select(rule => rule.PlotId).OfType<int>().Distinct()], token);
        var explained = records.Where(record => record.Explanation != RecordExplanation.None).ToList();

        var summaries = rules.Select(rule =>
        {
            var pattern = RecordPattern.Of(rule);

            return new RecordRuleSummary
            {
                Id = rule.Id,
                PoolId = rule.PoolId,
                Contains = rule.Contains,
                Direction = rule.Direction,
                Explanation = rule.Explanation,
                Line = rule.Line is { } line ? new NamedLine(line.Id, line.Name) : null,
                Plot = rule.PlotId is { } plotId ? seen.GetValueOrDefault(plotId) : null,
                IsElsewhere = rule.PlotId is { } ledTo && !seen.ContainsKey(ledTo),
                Records = explained.Count(record => RecordExplaining.IsAs(rule, record.Explanation, record.PlannedLineId, record.PlotIds) && pattern.Matches(record.Description, record.Amount))
            };
        });

        return new RecordRuleList([.. summaries], RecordExplaining.Ties(rules, records.Select(record => (record.Description, record.Amount))));
    }

    /// <summary>
    /// Returns how many ties there are among the rules of a pool the user has access to, over the pool's
    /// records, for the badge of the Rules tab: pairs of rules that find one record by phrases as long and
    /// lead to different places.
    /// </summary>
    public async Task<int> GetTieCountAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var rules = await RulesOfAsync(context, userId, poolId, token);

        if (rules.Count < 2) return 0;

        var records = await context.Records.AsNoTracking()
            .VisibleTo(userId)
            .Where(record => record.BankAccount!.PoolId == poolId)
            .Select(record => new { record.Description, record.Amount })
            .ToListAsync(token);

        return RecordExplaining.Ties(rules, records.Select(record => (record.Description, record.Amount))).Count;
    }

    /// <summary>
    /// Says in a pool where words lead, and runs the pool's rules over the records nobody said anything of,
    /// as one change. The words, one phrase or several with commas between them, go into the rule of the
    /// same direction that leads there already, and a rule is made only when there is none or it has no room
    /// left. A phrase that another rule of that direction has is taken out of it, and a rule left with no
    /// phrase leads where this one says, or is deleted when a rule leads there already. The answer says the
    /// rule that has the words, also where they were there already and nothing was written. A pool that is
    /// gone or not the user's to change takes none, and neither does a line that is not one of the pool or a
    /// plot that is not the user's to change.
    /// </summary>
    public async Task<ChangeResult> CreateAsync(int poolId, RecordRuleInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        RecordRules.Check(input);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (RecordPattern.Refusal(input.Contains) is { } refusal) return ChangeResult.Refused(refusal);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return ChangeResult.Gone;

        if (input.PlannedLineId is { } lineId && !await context.PlannedLines.EditableBy(userId).AnyAsync(line => line.Id == lineId && line.PoolId == poolId, token)) return ChangeResult.Gone;

        if (input.PlotId is { } plotId && !await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == plotId, token)) return ChangeResult.Gone;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        HashSet<int> touched = [poolId];
        var rule = await RecordRules.JoinAsync(context, poolId, input, token);
        var written = await context.SaveChangesAsync(token);
        var explained = await RecordRules.RunAsync(context, userId, poolId, touched, token);
        await transaction.CommitAsync(token);

        if (written == 0 && explained == 0) return ChangeResult.Had(rule.Id);

        changes.Notify(DataChange.Records, touched);

        return ChangeResult.Made(rule.Id);
    }

    /// <summary>
    /// Gives a rule other words to look for, one phrase or several with commas between them, and runs the
    /// pool's rules over the records nobody said anything of, as one change: what the rule explained before
    /// stays as it is. A phrase that another rule of the pool has, for the same direction, is refused with
    /// the sentence that names it.
    /// </summary>
    public async Task<ChangeResult> SetTextAsync(int ruleId, string contains, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (RecordPattern.Refusal(contains) is { } refusal) return ChangeResult.Refused(refusal);

        var phrases = RecordPattern.Phrases(contains);
        var text = RecordPattern.Join(phrases);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var rule = await context.RecordRules.EditableBy(userId).SingleOrDefaultAsync(rule => rule.Id == ruleId, token);

        if (rule is null) return ChangeResult.Gone;

        if (rule.Contains == text) return ChangeResult.Unchanged;

        var others = await context.RecordRules.AsNoTracking().Where(other => other.PoolId == rule.PoolId && other.Id != ruleId && other.Direction == rule.Direction).Select(other => other.Contains).ToListAsync(token);
        var taken = phrases.FirstOrDefault(phrase => others.Exists(other => RecordRules.Has(RecordPattern.Phrases(other), phrase)));

        if (taken is not null) return ChangeResult.Refused($"Another rule of the pool has \"{taken}\" already: take it out of one of the two.");

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        HashSet<int> touched = [rule.PoolId];
        rule.Contains = text;

        await context.SaveChangesAsync(token);
        await RecordRules.RunAsync(context, userId, rule.PoolId, touched, token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Records, touched);

        return ChangeResult.Stored;
    }

    /// <summary>
    /// Deletes a rule. The records it explained stay as they are.
    /// </summary>
    public async Task<ChangeResult> DeleteAsync(int ruleId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var rules = context.RecordRules.EditableBy(userId).Where(rule => rule.Id == ruleId);

        if (await rules.Select(rule => (int?)rule.PoolId).SingleOrDefaultAsync(token) is not { } poolId) return ChangeResult.Gone;

        if (await rules.ExecuteDeleteAsync(token) == 0) return ChangeResult.Gone;

        changes.Notify(DataChange.Records, poolId);

        return ChangeResult.Stored;
    }

    // The rules of a pool the user has access to, by their text, each with its line: what the sums of
    // explaining look at. Which plot a rule leads to is read apart, for the user (Summaries).
    private static Task<List<RecordRule>> RulesOfAsync(AllotmentDbContext context, int userId, int poolId, CancellationToken token) =>
        context.RecordRules.AsNoTracking()
            .VisibleTo(userId)
            .Where(rule => rule.PoolId == poolId)
            .Include(rule => rule.Line)
            .OrderBy(rule => rule.Contains)
            .ThenBy(rule => rule.Id)
            .ToListAsync(token);
}