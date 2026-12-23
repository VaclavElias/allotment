using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// Reads, creates and deletes the record rules of the pools the signed-in user has access to (D45), and runs
/// them: over the records nobody said anything of when a rule is made, and over the new rows of a statement.
/// A rule is changed by the owner and the editors of its pool.
/// </summary>
public class RecordRuleService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes)
{
    /// <summary>
    /// Returns the rules of a pool the user has access to, by their text, each with the line or the plot it
    /// leads to.
    /// </summary>
    public async Task<List<RecordRule>> GetPoolRulesAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        return await context.RecordRules.AsNoTracking()
            .VisibleTo(userId)
            .Where(rule => rule.PoolId == poolId)
            .Include(rule => rule.Line)
            .Include(rule => rule.Plot!)
            .ThenInclude(plot => plot.Pool)
            .OrderBy(rule => rule.Contains)
            .ThenBy(rule => rule.Id)
            .ToListAsync(token);
    }

    /// <summary>
    /// Makes a rule in a pool and runs the pool's rules over the records nobody said anything of. A rule of
    /// the same text and the same direction is not made twice: the one that is there leads where this one
    /// says. Returns null when the pool is gone or not the user's to change, when the line is not one of the
    /// pool, or when the plot is not the user's to change.
    /// </summary>
    public async Task<RecordRule?> CreateAsync(int poolId, RecordRuleInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var contains = RequiredText.Trim(input.Contains, RecordRule.ContainsMaxLength, "rule's text");
        Check(input);

        var userId = await currentUser.GetIdForCreatingAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return null;

        if (input.PlannedLineId is { } lineId && !await context.PlannedLines.EditableBy(userId).AnyAsync(line => line.Id == lineId && line.PoolId == poolId, token)) return null;

        if (input.PlotId is { } plotId && !await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == plotId, token)) return null;

        var rules = await context.RecordRules.Where(rule => rule.PoolId == poolId).ToListAsync(token);
        var rule = rules.Find(rule => rule.Direction == input.Direction && string.Equals(rule.Contains, contains, StringComparison.OrdinalIgnoreCase));

        if (rule is null)
        {
            rule = new RecordRule { PoolId = poolId, Contains = contains, Direction = input.Direction, Position = rules.Count == 0 ? 0 : rules.Max(rule => rule.Position) + 1 };
            context.RecordRules.Add(rule);
        }

        rule.Explanation = input.Explanation;
        rule.PlannedLineId = input.PlannedLineId;
        rule.PlotId = input.PlotId;

        await context.SaveChangesAsync(token);

        var open = await context.Records
            .EditableBy(userId)
            .Where(record => record.Account!.PoolId == poolId && (record.Explanation == RecordExplanation.None || (record.Explanation == RecordExplanation.Income && record.Amount > 0)))
            .ToListAsync(token);

        await ExplainAsync(context, poolId, open, token);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);

        return rule;
    }

    /// <summary>
    /// Deletes a rule. The records it explained stay as they are. A rule that is gone or not the user's to
    /// change is left alone.
    /// </summary>
    public async Task DeleteAsync(int ruleId, CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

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

        foreach (var record in records.Where(RecordExplaining.IsOpen))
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