namespace Allotment.Services;

/// <summary>
/// Reads, creates, changes and deletes the record rules of the pools the signed-in user has access to (D45),
/// and runs them: over the records nobody said anything of when a rule is made or given other words, and over
/// the new rows of a statement. A rule's text is one phrase or several with commas between them.
/// A rule is changed by the owner and the editors of its pool. What is read is a read model, which says where
/// a rule leads as far as the user sees it (D66).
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
            .Where(record => record.Account!.PoolId == poolId)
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
            .Where(record => record.Account!.PoolId == poolId)
            .Select(record => new { record.Description, record.Amount })
            .ToListAsync(token);

        return RecordExplaining.Ties(rules, records.Select(record => (record.Description, record.Amount))).Count;
    }

    /// <summary>
    /// Says in a pool where words lead, and runs the pool's rules over the records nobody said anything of.
    /// The words, one phrase or several with commas between them, go into the rule of the same direction
    /// that leads there already, and a rule is made only when there is none or it has no room left. A phrase
    /// that another rule of that direction has is taken out of it, and a rule left with no phrase leads where
    /// this one says, or is deleted when a rule leads there already. Returns the rule that has the words, or
    /// null when the pool is gone or not the user's to change, when the line is not one of the pool, or when
    /// the plot is not the user's to change.
    /// </summary>
    public async Task<RecordRule?> CreateAsync(int poolId, RecordRuleInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var phrases = Phrases(input.Contains, nameof(input));
        Check(input);

        var userId = currentUser.GetIdForCreating();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return null;

        if (input.PlannedLineId is { } lineId && !await context.PlannedLines.EditableBy(userId).AnyAsync(line => line.Id == lineId && line.PoolId == poolId, token)) return null;

        if (input.PlotId is { } plotId && !await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == plotId, token)) return null;

        var rules = await context.RecordRules.Where(rule => rule.PoolId == poolId).OrderBy(rule => rule.Position).ThenBy(rule => rule.Id).ToListAsync(token);
        var sameWay = rules.Where(rule => rule.Direction == input.Direction).ToList();
        var leading = sameWay.Where(rule => rule.Explanation == input.Explanation && rule.PlannedLineId == input.PlannedLineId && rule.PlotId == input.PlotId).ToList();

        // The words lead where this says from now on: no other rule of the direction keeps one of them.
        foreach (var other in sameWay.Except(leading).ToList())
        {
            var had = RecordPattern.Phrases(other.Contains);
            var kept = had.Where(phrase => !Has(phrases, phrase)).ToList();

            if (kept.Count == had.Count) continue;

            if (kept.Count > 0)
            {
                other.Contains = RecordPattern.Join(kept);
            }
            else if (leading.Count == 0)
            {
                leading.Add(other);
            }
            else
            {
                context.RecordRules.Remove(other);
            }
        }

        var missing = phrases.Where(phrase => !leading.Exists(rule => Has(RecordPattern.Phrases(rule.Contains), phrase))).ToList();
        var rule = missing.Count == 0
            ? leading.Find(rule => Has(RecordPattern.Phrases(rule.Contains), phrases[0]))
            : leading.Find(rule => RecordPattern.Join([.. RecordPattern.Phrases(rule.Contains), .. missing]).Length <= RecordRule.ContainsMaxLength);

        if (rule is null)
        {
            rule = new RecordRule { PoolId = poolId, Contains = RecordPattern.Join(missing), Direction = input.Direction, Position = rules.Count == 0 ? 0 : rules.Max(rule => rule.Position) + 1 };
            context.RecordRules.Add(rule);
        }
        else if (missing.Count > 0)
        {
            rule.Contains = RecordPattern.Join([.. RecordPattern.Phrases(rule.Contains), .. missing]);
        }

        rule.Explanation = input.Explanation;
        rule.PlannedLineId = input.PlannedLineId;
        rule.PlotId = input.PlotId;

        await context.SaveChangesAsync(token);
        await RunAsync(context, userId, poolId, token);

        changes.Notify(DataChange.Records);

        return rule;
    }

    /// <summary>
    /// Gives a rule other words to look for, one phrase or several with commas between them, and runs the
    /// pool's rules over the records nobody said anything of: what the rule explained before stays as it is.
    /// A phrase that another rule of the pool has, for the same direction, is refused. A rule that is gone or
    /// not the user's to change is left alone.
    /// </summary>
    public async Task SetTextAsync(int ruleId, string contains, CancellationToken token = default)
    {
        var phrases = Phrases(contains, nameof(contains));
        var text = RecordPattern.Join(phrases);

        if (currentUser.GetIdForWriting() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var rule = await context.RecordRules.EditableBy(userId).SingleOrDefaultAsync(rule => rule.Id == ruleId, token);

        if (rule is null || rule.Contains == text) return;

        var others = await context.RecordRules.AsNoTracking().Where(other => other.PoolId == rule.PoolId && other.Id != ruleId && other.Direction == rule.Direction).Select(other => other.Contains).ToListAsync(token);
        var taken = phrases.Find(phrase => others.Exists(other => Has(RecordPattern.Phrases(other), phrase)));

        if (taken is not null)
        {
            throw new ArgumentException($"Another rule of the pool has \"{taken}\" already: take it out of one of the two.", nameof(contains));
        }

        rule.Contains = text;

        await context.SaveChangesAsync(token);
        await RunAsync(context, userId, rule.PoolId, token);

        changes.Notify(DataChange.Records);
    }

    /// <summary>
    /// Deletes a rule. The records it explained stay as they are. A rule that is gone or not the user's to
    /// change is left alone.
    /// </summary>
    public async Task DeleteAsync(int ruleId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var deleted = await context.RecordRules.EditableBy(userId).Where(rule => rule.Id == ruleId).ExecuteDeleteAsync(token);

        if (deleted == 0) return;

        changes.Notify(DataChange.Records);
    }

    /// <summary>
    /// Explains with a pool's rules those of the records that nobody said anything of, and returns how many
    /// a rule found. The records are of the pool's accounts and are tracked by the context, new or loaded;
    /// nothing is stored here.
    /// </summary>
    internal static async Task<int> ExplainAsync(AllotmentDbContext context, int poolId, IEnumerable<Record> records, CancellationToken token)
    {
        var rules = await context.RecordRules.AsNoTracking().Where(rule => rule.PoolId == poolId).Include(rule => rule.Line).ToListAsync(token);

        if (rules.Count == 0) return 0;

        var explained = 0;

        foreach (var record in records.Where(record => RecordExplaining.IsOpen(record.Explanation, record.Amount)))
        {
            if (RecordExplaining.RuleFor(record.Description, record.Amount, rules) is not { } rule) continue;

            record.Explanation = rule.Explanation;
            record.PlannedLineId = rule.PlannedLineId;

            if (rule.PlotId is { } plotId)
            {
                record.Shares.Add(new RecordShare { PlotId = plotId });
            }

            explained++;
        }

        return explained;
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

    // Runs a pool's rules, as they are stored, over the records of the pool nobody said anything of.
    private static async Task RunAsync(AllotmentDbContext context, int userId, int poolId, CancellationToken token)
    {
        var open = await context.Records
            .EditableBy(userId)
            .Where(record => record.Account!.PoolId == poolId && (record.Explanation == RecordExplanation.None || (record.Explanation == RecordExplanation.Income && record.Amount > 0)))
            .ToListAsync(token);

        await ExplainAsync(context, poolId, open, token);
        await context.SaveChangesAsync(token);
    }

    // The phrases of what was typed, which are at least one and fit a rule's text when they are put together.
    private static List<string> Phrases(string contains, string parameterName)
    {
        var text = RequiredText.Trim(contains, RecordRule.ContainsMaxLength, "rule's text", parameterName);
        List<string> phrases = [.. RecordPattern.Phrases(text)];

        if (phrases.Count == 0 || RecordPattern.Join(phrases).Length > RecordRule.ContainsMaxLength)
        {
            throw new ArgumentException($"A rule's text has words to look for, with commas between them, in {RecordRule.ContainsMaxLength} characters at most.", parameterName);
        }

        return phrases;
    }

    private static bool Has(IEnumerable<string> phrases, string phrase) => phrases.Any(other => RecordPattern.AreSame(other, phrase));

    // A rule never leaves a record unexplained, and leads to a line, to one plot or to neither, as its kind says.
    private static void Check(RecordRuleInput input)
    {
        var isWhole = input.Explanation switch
        {
            RecordExplanation.Line => input.PlannedLineId is not null && input.PlotId is null,
            RecordExplanation.Plots => input.PlotId is not null && input.PlannedLineId is null,
            RecordExplanation.Income or RecordExplanation.Transfer => input.PlannedLineId is null && input.PlotId is null,
            _ => false
        };

        if (!isWhole)
        {
            throw new ArgumentException("A rule leads to a planned line, to a plot, to income or to a transfer.", nameof(input));
        }
    }
}