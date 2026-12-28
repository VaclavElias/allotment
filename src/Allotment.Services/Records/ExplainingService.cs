namespace Allotment.Services;

/// <summary>
/// Says what the records of the pools the signed-in user may change are (D44): by hand, with a record rule
/// for those that come after where one is asked for, by the planned lines that were offered, and by a
/// planned line that is made of them ("Plan this"). Each is one change, which says how it ended (D53) and
/// tells the pages once (D54, D55). A record is explained by the owner and the editors of its account's pool.
/// </summary>
public class ExplainingService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider)
{
    /// <summary>
    /// What is said of a record that reaches a plot the user may not change, when how it is divided would change (D66).
    /// </summary>
    public const string DivisionIsNotYours = "A part of this is given to a plot that is not yours to change, so how it is divided stays as it is.";

    private const string DoesNotFit = "This does not fit the record: only money in is income, an income is the line of money in and a commitment the line of money out.";

    /// <summary>
    /// Says what records are, all in the same way: they pay a planned line of their pool or are one, they
    /// are given to plots by parts, they are the pool's income, they are a transfer between the user's own
    /// accounts, or, with <see cref="RecordExplanation.None"/>, nothing is said of them any more and they
    /// are as they started. Where <see cref="ExplanationInput.RuleText"/> is given, a rule of the records'
    /// pool that leads to the same place is joined and run in the same change.
    /// <para>
    /// A record that is as said already is not written. One the explanation does not fit is left, one that
    /// is gone or not the user's to change is left, and so is one a part of which is given to a plot the
    /// user may not change, since how such a record is divided is not the user's to change (D66): the
    /// stored parts are asked, one that came after the dialog opened too. Where none could be changed, the
    /// answer says why. A line or a plot that is gone or not the user's to change refuses the whole.
    /// </para>
    /// </summary>
    public async Task<ChangeResult> ExplainAsync(IReadOnlyCollection<int> recordIds, ExplanationInput said, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(recordIds);
        ArgumentNullException.ThrowIfNull(said);
        said.Check();

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (said.Refusal() is { } refusal) return ChangeResult.Refused(refusal);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        var records = await context.Records
            .EditableBy(userId)
            .Where(record => recordIds.Contains(record.Id))
            .Include(record => record.BankAccount)
            .Include(record => record.Shares)
            .ToListAsync(token);

        if (records.Count == 0) return ChangeResult.Gone;

        var line = said.PlannedLineId is { } lineId
            ? await context.PlannedLines.AsNoTracking().EditableBy(userId).SingleOrDefaultAsync(line => line.Id == lineId, token)
            : null;

        if (said.Explanation == RecordExplanation.Line && line is null) return ChangeResult.Gone;

        // The plots that are named and those the records are given to, of which these are the user's to
        // change, each with its pool.
        var plotIds = said.Shares.Select(share => share.PlotId).Concat(records.SelectMany(record => record.Shares).Select(share => share.PlotId)).Distinct().ToList();
        var poolOfPlot = plotIds.Count == 0
            ? []
            : await context.Plots.EditableBy(userId).Where(plot => plotIds.Contains(plot.Id)).ToDictionaryAsync(plot => plot.Id, plot => plot.PoolId, token);

        if (said.Shares.Any(share => !poolOfPlot.ContainsKey(share.PlotId))) return ChangeResult.Gone;

        // Of the records it fits, those that are not as said already are changed, but for those that reach
        // a plot the user may not change.
        var fitting = records.Where(record => RecordExplaining.Fits(said.Explanation, record.Amount, line?.Kind) && (line is null || line.PoolId == record.BankAccount?.PoolId)).ToList();
        var differing = fitting.Where(record => !IsAs(record, said)).ToList();
        var free = differing.Where(record => record.Shares.TrueForAll(share => poolOfPlot.ContainsKey(share.PlotId))).ToList();
        var unfitting = records.Count - fitting.Count;
        var held = differing.Count - free.Count;
        var changed = free.Count;

        if (changed == 0 && held > 0) return ChangeResult.Refused(DivisionIsNotYours);

        if (changed == 0 && unfitting > 0) return ChangeResult.Refused(DoesNotFit);

        HashSet<int> touched = [];

        foreach (var record in free)
        {
            touched.Add(record.BankAccount!.PoolId);
            touched.UnionWith(record.Shares.Select(share => share.PlotId).Concat(said.Shares.Select(share => share.PlotId)).Select(plotId => poolOfPlot[plotId]));

            Set(record, said);
        }

        var left = recordIds.Distinct().Count() - records.Count + unfitting + held;
        var isStored = changed > 0;

        if (changed > 0) await context.SaveChangesAsync(token);

        if (said.RuleText is { } words)
        {
            isStored |= await JoinRuleAsync(context, userId, records, said, words, touched, token);
        }

        if (!isStored) return ChangeResult.Of(0, left);

        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Records, touched);

        return changed > 0 ? ChangeResult.Of(changed, left) : ChangeResult.Stored;
    }

    /// <summary>
    /// Says of each record the planned line it pays or is, by the record's id: the offers of
    /// <see cref="RecordQueries.GetLineOffersAsync"/> that the user accepted, in one go. The write names its
    /// condition: only a record nobody said anything of meanwhile takes its line, of its own pool and of the
    /// way its money went. Every other one is left and counted, and so is what is not the user's to change.
    /// </summary>
    public async Task<ChangeResult> ExplainByLinesAsync(IReadOnlyDictionary<int, int> lineOfRecord, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(lineOfRecord);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var lineIds = lineOfRecord.Values.Distinct().ToList();
        var lines = await context.PlannedLines.AsNoTracking().EditableBy(userId).Where(line => lineIds.Contains(line.Id)).ToListAsync(token);

        HashSet<int> touched = [];
        var changed = 0;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        foreach (var line in lines)
        {
            var recordIds = lineOfRecord.Where(offer => offer.Value == line.Id).Select(offer => offer.Key).ToList();
            var isIncome = line.Kind == PlannedLineKind.Income;

            var taken = await context.Records
                .EditableBy(userId)
                .Open()
                .Where(record => recordIds.Contains(record.Id) && record.BankAccount!.PoolId == line.PoolId && record.Amount > 0 == isIncome)
                .ExecuteUpdateAsync(change => change
                    .SetProperty(record => record.Explanation, RecordExplanation.Line)
                    .SetProperty(record => record.PlannedLineId, line.Id), token);

            if (taken == 0) continue;

            changed += taken;
            touched.Add(line.PoolId);
        }

        await transaction.CommitAsync(token);

        if (changed > 0) changes.Notify(DataChange.Records, touched);

        return ChangeResult.Of(changed, lineOfRecord.Count - changed);
    }

    /// <summary>
    /// "Plan this" as one change (D55): makes a planned line in a pool, gives it every record it was opened
    /// for, joins the rule for the records that come after where one is asked for and runs the pool's rules,
    /// in one transaction, and tells once. The answer says the line's id.
    /// <para>
    /// The write names what it expects of each record: what it was said to be when the user saw it, and no
    /// line. A record that is given to plots can be planned and one that pays another line cannot; a note
    /// written meanwhile refuses nothing. Where a record is no longer that, is gone, or is not of the pool,
    /// the answer is <see cref="ChangeOutcome.ChangedMeanwhile"/> and nothing is left behind, no line and no
    /// rule. A record a part of which is given to a plot the user may not change refuses the whole (D66).
    /// </para>
    /// </summary>
    public async Task<ChangeResult> PlanAsync(int poolId, PlanInput plan, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (plan.Records.Count == 0)
        {
            throw new ArgumentException("A planned line is made of at least one record here.", nameof(plan));
        }

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (plan.Refusal() is { } refusal) return ChangeResult.Refused(refusal);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return ChangeResult.Gone;

        var plotIds = plan.Line.Shares.Select(share => share.PlotId).ToList();
        var poolOfPlot = plotIds.Count == 0
            ? []
            : await context.Plots.EditableBy(userId).Where(plot => plotIds.Contains(plot.Id)).ToDictionaryAsync(plot => plot.Id, plot => plot.PoolId, token);

        if (poolOfPlot.Count != plotIds.Count) return ChangeResult.Gone;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        var line = PlannedLineService.NewLine(poolId, plan.Kind, plan.Line, timeProvider.GetUtcNow().UtcDateTime);

        context.PlannedLines.Add(line);
        await context.SaveChangesAsync(token);

        var recordIds = plan.Records.Select(record => record.Id).Distinct().ToList();

        if (await TakeAsync(context, userId, line, plan.Records, token) != recordIds.Count) return ChangeResult.ChangedMeanwhile;

        // The records are the line's now and locked until the end, so the parts they have are those that go.
        var editablePlots = context.Plots.EditableBy(userId);

        var parts = await context.RecordShares
            .Where(share => recordIds.Contains(share.RecordId))
            .Select(share => new { share.Plot!.PoolId, CanChange = editablePlots.Any(plot => plot.Id == share.PlotId) })
            .ToListAsync(token);

        if (parts.Exists(part => !part.CanChange)) return ChangeResult.Refused(DivisionIsNotYours);

        if (parts.Count > 0)
        {
            await context.RecordShares.Where(share => recordIds.Contains(share.RecordId)).ExecuteDeleteAsync(token);
        }

        HashSet<int> touched = [poolId, .. poolOfPlot.Values, .. parts.Select(part => part.PoolId)];

        if (plan.RuleText is { } words)
        {
            var rule = new RecordRuleInput
            {
                Contains = words,
                Direction = plan.Kind == PlannedLineKind.Income ? RecordDirection.In : RecordDirection.Out,
                Explanation = RecordExplanation.Line,
                PlannedLineId = line.Id
            };

            await RecordRules.JoinAsync(context, poolId, rule, token);
            await context.SaveChangesAsync(token);
            await RecordRules.RunAsync(context, userId, poolId, touched, token);
        }

        await transaction.CommitAsync(token);

        changes.Notify(new ChangeNotice(new[] { DataChange.Plan, DataChange.Records }, touched));

        return ChangeResult.Made(line.Id);
    }

    // Gives the line the records, each only while it is still what the user saw and pays no line, is of the
    // line's pool and goes the line's way, and returns how many took it: one statement for each thing the
    // records were seen as, which carries its condition.
    private static async Task<int> TakeAsync(AllotmentDbContext context, int userId, PlannedLine line, IReadOnlyList<RepeatedRecord> records, CancellationToken token)
    {
        var isIncome = line.Kind == PlannedLineKind.Income;
        var taken = 0;

        foreach (var seen in records.GroupBy(record => record.Explanation))
        {
            var recordIds = seen.Select(record => record.Id).Distinct().ToList();
            var seenAs = seen.Key;

            taken += await context.Records
                .EditableBy(userId)
                .Where(record => recordIds.Contains(record.Id)
                    && record.BankAccount!.PoolId == line.PoolId
                    && record.Explanation == seenAs
                    && record.PlannedLineId == null
                    && record.Amount > 0 == isIncome)
                .ExecuteUpdateAsync(change => change
                    .SetProperty(record => record.Explanation, RecordExplanation.Line)
                    .SetProperty(record => record.PlannedLineId, line.Id), token);
        }

        return taken;
    }

    // Joins the rule that says of the records that come after what was said of these, and runs the pool's
    // rules. Returns whether anything was written.
    private static async Task<bool> JoinRuleAsync(AllotmentDbContext context, int userId, List<Record> records, ExplanationInput said, string words, HashSet<int> touched, CancellationToken token)
    {
        var poolIds = records.Select(record => record.BankAccount!.PoolId).Distinct().ToList();

        if (poolIds.Count != 1)
        {
            throw new ArgumentException("A rule is one pool's: the records it is made of are of several.");
        }

        var rule = new RecordRuleInput
        {
            Contains = words,
            Direction = records.TrueForAll(record => record.Amount > 0) ? RecordDirection.In : records.TrueForAll(record => record.Amount < 0) ? RecordDirection.Out : RecordDirection.Any,
            Explanation = said.Explanation,
            PlannedLineId = said.PlannedLineId,
            PlotId = said.Shares.Count == 1 ? said.Shares[0].PlotId : null
        };

        await RecordRules.JoinAsync(context, poolIds[0], rule, token);
        var written = await context.SaveChangesAsync(token);
        var explained = await RecordRules.RunAsync(context, userId, poolIds[0], touched, token);

        if (written == 0 && explained == 0) return false;

        touched.Add(poolIds[0]);

        return true;
    }

    // Whether a record is as the explanation says already: what it is, the line it pays and its parts.
    private static bool IsAs(Record record, ExplanationInput said)
    {
        var explanation = said.Explanation == RecordExplanation.None ? RecordExplaining.StartsAs(record.Amount) : said.Explanation;

        return record.Explanation == explanation
            && record.PlannedLineId == said.PlannedLineId
            && record.Shares.Count == said.Shares.Count
            && said.Shares.All(wanted => record.Shares.Exists(share => share.PlotId == wanted.PlotId && share.Parts == wanted.Parts));
    }

    // What is said of a record is put in the place of what was said before: the line, and the shares, of
    // which those that stay keep their rows. Nothing said puts the record back where it started (D67).
    private static void Set(Record record, ExplanationInput said)
    {
        record.Explanation = said.Explanation == RecordExplanation.None ? RecordExplaining.StartsAs(record.Amount) : said.Explanation;
        record.PlannedLineId = said.PlannedLineId;

        record.Shares.RemoveAll(share => !said.Shares.Any(wanted => wanted.PlotId == share.PlotId));

        foreach (var wanted in said.Shares)
        {
            if (record.Shares.Find(share => share.PlotId == wanted.PlotId) is { } share)
            {
                share.Parts = wanted.Parts;
            }
            else
            {
                record.Shares.Add(new RecordShare { PlotId = wanted.PlotId, Parts = wanted.Parts });
            }
        }
    }
}