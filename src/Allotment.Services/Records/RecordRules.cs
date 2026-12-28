namespace Allotment.Services;

/// <summary>
/// What the record rules of a pool do on a context somebody else holds (D45, D55): a rule is joined, and the
/// rules are run over the records nobody said anything of. Whoever asks holds the transaction, so a rule
/// that is made and run is one change: <see cref="RecordRuleService"/>, <see cref="ExplainingService"/> and
/// <see cref="StatementImportService"/> share it.
/// </summary>
internal static class RecordRules
{
    /// <summary>
    /// Says in a pool where words lead. The words, one phrase or several with commas between them, go into
    /// the rule of the same direction that leads there already, and a rule is made only when there is none
    /// or it has no room left. A phrase that another rule of that direction has is taken out of it, and a
    /// rule left with no phrase leads where this one says, or is deleted when a rule leads there already.
    /// Returns the rule that has the words; nothing is stored here.
    /// </summary>
    internal static async Task<RecordRule> JoinAsync(AllotmentDbContext context, int poolId, RecordRuleInput input, CancellationToken token)
    {
        var phrases = RecordPattern.Phrases(input.Contains);
        var rules = await context.RecordRules.Where(rule => rule.PoolId == poolId).OrderBy(rule => rule.Position).ThenBy(rule => rule.Id).ToListAsync(token);
        var sameWay = rules.Where(rule => rule.Direction == input.Direction).ToList();
        var leading = sameWay.Where(rule => rule.Explanation == input.Explanation && rule.PlannedLineId == input.PlannedLineId && rule.PlotId == input.PlotId).ToList();

        // The words lead where this says from now on: no other rule of the direction keeps one of them.
        foreach (var other in sameWay.Except(leading).ToList())
        {
            var had = RecordPattern.Phrases(other.Contains);
            var kept = had.Where(phrase => !Has(phrases, phrase)).ToList();

            if (kept.Count == had.Count) continue;

            // A rule left with no phrase leads where this one says, or goes where a rule leads there already.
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

        // The phrases no rule that leads there has yet go into one with room for them, or into a new rule after all the others.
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

        // A rule that was taken over leads there from now on.
        rule.Explanation = input.Explanation;
        rule.PlannedLineId = input.PlannedLineId;
        rule.PlotId = input.PlotId;

        return rule;
    }

    /// <summary>
    /// Runs a pool's rules, as they are stored, over the records of the pool nobody said anything of, those
    /// the user may change, and stores what they explained. Returns how many a rule found, and adds to
    /// <paramref name="touched"/> the pools of the plots the records were given to.
    /// </summary>
    internal static async Task<int> RunAsync(AllotmentDbContext context, int userId, int poolId, ISet<int> touched, CancellationToken token)
    {
        var open = await context.Records
            .EditableBy(userId)
            .Open()
            .Where(record => record.BankAccount!.PoolId == poolId)
            .ToListAsync(token);

        var explained = await ExplainAsync(context, poolId, open, touched, token);

        if (explained > 0) await context.SaveChangesAsync(token);

        return explained;
    }

    /// <summary>
    /// Explains with a pool's rules those of the records that nobody said anything of, and returns how many
    /// a rule found. The records are of the pool's accounts and are tracked by the context, new or loaded;
    /// nothing is stored here. The pools of the plots they were given to are added to <paramref name="touched"/>.
    /// </summary>
    internal static async Task<int> ExplainAsync(AllotmentDbContext context, int poolId, IEnumerable<Record> records, ISet<int> touched, CancellationToken token)
    {
        var open = records.Where(record => RecordExplaining.IsOpen(record.Explanation, record.Amount)).ToList();

        if (open.Count == 0) return 0;

        var rules = await context.RecordRules.AsNoTracking()
            .Where(rule => rule.PoolId == poolId)
            .Include(rule => rule.Line)
            .Include(rule => rule.Plot)
            .ToListAsync(token);

        if (rules.Count == 0) return 0;

        var explained = 0;

        foreach (var record in open)
        {
            if (RecordExplaining.RuleFor(record.Description, record.Amount, rules) is not { } rule) continue;

            record.Explanation = rule.Explanation;
            record.PlannedLineId = rule.PlannedLineId;

            if (rule.Plot is { } plot)
            {
                record.Shares.Add(new RecordShare { PlotId = plot.Id });
                touched.Add(plot.PoolId);
            }

            explained++;
        }

        return explained;
    }

    internal static bool Has(IEnumerable<string> phrases, string phrase) => phrases.Any(other => RecordPattern.AreSame(other, phrase));

    /// <summary>
    /// Throws for a rule no dialog sends: one that would leave a record unexplained, or that does not lead
    /// to a line, to one plot or to neither, as its kind says.
    /// </summary>
    internal static void Check(RecordRuleInput input)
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