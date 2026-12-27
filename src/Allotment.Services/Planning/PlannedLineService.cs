namespace Allotment.Services;

/// <summary>
/// Reads, creates, changes and deletes the planned lines, the incomes and the commitments, of the pools the
/// signed-in user has access to. A line is changed by its pool's owner and editors, and a share is put only
/// into a plot the user may change too. Every change says how it ended (D53) and tells once, with the line's
/// pool and the pools of its plots (D54).
/// </summary>
public class PlannedLineService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider)
{
    /// <summary>
    /// What refuses another amount from a date on which the line, or after which, falls no more.
    /// </summary>
    public const string FallsNoMore = "The line does not fall on that date or after it, so there is nothing to change. Pick an earlier date.";

    // What a line takes with it: the record rules that led to it, and the explanations of the records that paid it.
    private static readonly DataChange[] _whatADeletionChanges = [DataChange.Plan, DataChange.Records];
    /// <summary>
    /// The longest interval a schedule takes: ten years.
    /// </summary>
    public const int MaxIntervalMonths = PlannedLineInput.MaxIntervalMonths;

    /// <summary>
    /// Returns the lines of a pool the user has access to, and the commitments of other pools that go out of
    /// one of its plots, by name. Each line has the parts the user sees, each with its plot and what it
    /// comes to.
    /// </summary>
    public async Task<List<LineSummary>> GetPoolLinesAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.VisibleTo(userId).AnyAsync(pool => pool.Id == poolId, token)) return [];

        return await LoadAsync(context, userId, lines => lines.Where(line => line.PoolId == poolId || line.Shares.Any(share => share.Plot!.PoolId == poolId)), token);
    }

    /// <summary>
    /// Returns the commitments that go out of a plot the user has access to, by name, each with the parts
    /// the user sees.
    /// </summary>
    public async Task<List<LineSummary>> GetPlotLinesAsync(int plotId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Plots.VisibleTo(userId).AnyAsync(plot => plot.Id == plotId, token)) return [];

        return await LoadAsync(context, userId, lines => lines.Where(line => line.Shares.Any(share => share.PlotId == plotId)), token);
    }

    /// <summary>
    /// Creates an income or a commitment in a pool, and says its id. What cannot be a line of the kind is
    /// refused with the sentence of <see cref="PlannedLineInput.Refusal(PlannedLineKind)"/>. A pool that is
    /// gone or not the user's to change is <see cref="ChangeOutcome.Gone"/>, and so is a share that names a
    /// plot the user may not change.
    /// </summary>
    public async Task<ChangeResult> CreateAsync(int poolId, PlannedLineKind kind, PlannedLineInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (input.Refusal(kind) is { } refusal) return ChangeResult.Refused(refusal);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return ChangeResult.Gone;

        // An income has no share, and nothing to ask of its plots.
        var plotIds = input.Shares.Select(share => share.PlotId).ToList();
        List<int> plotPoolIds = plotIds.Count == 0 ? [] : await context.Plots.EditableBy(userId).Where(plot => plotIds.Contains(plot.Id)).Select(plot => plot.PoolId).ToListAsync(token);

        if (plotPoolIds.Count != plotIds.Count) return ChangeResult.Gone;

        var line = NewLine(poolId, kind, input, timeProvider.GetUtcNow().UtcDateTime);

        context.PlannedLines.Add(line);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan, plotPoolIds.Append(poolId));

        return ChangeResult.Made(line.Id);
    }

    /// <summary>
    /// Changes a line: its name, its amount, its schedule and its shares, as one change that names the
    /// version the line was shown with (Q36). The line's row is written with its shares, also where only
    /// they change, so the version moves with either; where the line has moved since it was shown, by
    /// another save or by a plot that was deleted with a share of it, nothing is stored and the answer is
    /// <see cref="ChangeOutcome.ChangedMeanwhile"/>. A save that asks for what is stored already writes
    /// nothing and leaves the version.
    /// <para>
    /// The shares in plots the user may not change stay as they are, and where the line has one, how it is
    /// divided is not the user's to change, since another weight moves that plot's part (D66): the shares
    /// sent are then those the user was shown, or the change is refused with a sentence, as what was typed
    /// wrong is. A line that is gone or not the user's to change is <see cref="ChangeOutcome.Gone"/>, and so
    /// is one whose new shares name a plot that is.
    /// </para>
    /// </summary>
    public async Task<ChangeResult> UpdateAsync(int lineId, PlannedLineInput input, byte[] version, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(version);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var line = await context.PlannedLines.EditableBy(userId).Include(line => line.Shares).SingleOrDefaultAsync(line => line.Id == lineId, token);

        if (line is null) return ChangeResult.Gone;

        if (input.Refusal(line.Kind) is { } refusal) return ChangeResult.Refused(refusal);

        var plotIds = line.Shares.Select(share => share.PlotId).Union(input.Shares.Select(share => share.PlotId)).ToList();
        var editablePlots = await context.Plots.EditableBy(userId).Where(plot => plotIds.Contains(plot.Id)).Select(plot => new { plot.Id, plot.PoolId }).ToListAsync(token);
        var editablePlotIds = editablePlots.Select(plot => plot.Id).ToList();

        var name = input.Name.Trim();
        var amount = Currencies.Round(input.Amount, input.Currency);
        var shown = line.Shares.Where(share => editablePlotIds.Contains(share.PlotId)).ToList();
        var isDividedAsShown = IsDividedAs(shown, input.Shares);

        if (isDividedAsShown && IsAs(line, input, name, amount)) return ChangeResult.Unchanged;

        // Asked before the plots and the division are: of a line that moved, what the user was shown is no
        // longer what there is, a plot that went with one of its shares included.
        if (!line.Version.AsSpan().SequenceEqual(version)) return ChangeResult.ChangedMeanwhile;

        if (input.Shares.Any(share => !editablePlotIds.Contains(share.PlotId))) return ChangeResult.Gone;

        if (shown.Count < line.Shares.Count && !isDividedAsShown) return ChangeResult.Refused(ExplainingService.DivisionIsNotYours);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        // The line's own row first, and always: its write is what moves the version, and it names the one
        // the line was read with, so a save that came between leaves no row to write.
        var written = await context.PlannedLines
            .Where(stored => stored.Id == lineId && stored.Version == version)
            .ExecuteUpdateAsync(change => change
                .SetProperty(stored => stored.Name, name)
                .SetProperty(stored => stored.Amount, amount)
                .SetProperty(stored => stored.Currency, input.Currency)
                .SetProperty(stored => stored.StartsOn, input.StartsOn)
                .SetProperty(stored => stored.IntervalMonths, input.IntervalMonths)
                .SetProperty(stored => stored.EndsOn, input.EndsOn), token);

        if (written == 0)
        {
            return await context.PlannedLines.AnyAsync(stored => stored.Id == lineId, token) ? ChangeResult.ChangedMeanwhile : ChangeResult.Gone;
        }

        line.Shares.RemoveAll(share => editablePlotIds.Contains(share.PlotId) && !input.Shares.Any(wanted => wanted.PlotId == share.PlotId));

        foreach (var wanted in input.Shares)
        {
            if (line.Shares.Find(share => share.PlotId == wanted.PlotId) is { } share)
            {
                share.Parts = wanted.Parts;
            }
            else
            {
                line.Shares.Add(new PlannedLineShare { PlotId = wanted.PlotId, Parts = wanted.Parts });
            }
        }

        await context.SaveChangesAsync(token);
        await transaction.CommitAsync(token);

        // The line's pool, and the pools of the plots it went out of and goes out of now. A plot the user
        // may not change keeps its part, and nothing of that pool's own moved.
        changes.Notify(DataChange.Plan, editablePlots.Select(plot => plot.PoolId).Append(line.PoolId));

        return ChangeResult.Stored;
    }

    /// <summary>
    /// Gives a line another amount from a date on, and keeps what was planned before it: the line ends on the
    /// day before it next falls, and a copy with the new amount begins there. A line that has not fallen yet
    /// by that date only takes the new amount. An amount that is nothing once it is rounded is refused with a
    /// sentence, and so is a date from which the line falls no more (<see cref="FallsNoMore"/>). A line that
    /// has the amount already is not written, and one that is gone or not the user's to change is
    /// <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> ChangeFromAsync(int lineId, DateOnly from, decimal amount, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var line = await context.PlannedLines.EditableBy(userId)
            .Include(line => line.Shares)
            .ThenInclude(share => share.Plot)
            .SingleOrDefaultAsync(line => line.Id == lineId, token);

        if (line is null) return ChangeResult.Gone;

        var newAmount = Currencies.Round(amount, line.Currency);

        if (newAmount <= 0) return ChangeResult.Refused(PlannedLineInput.AmountAboveZero);

        var schedule = new Schedule(line.StartsOn, line.IntervalMonths, line.EndsOn);
        var next = schedule.NextFrom(Month.Of(from));

        if (next < from)
        {
            next = schedule.NextFrom(Month.Of(from).AddMonths(1));
        }

        if (next is not { } firstChanged) return ChangeResult.Refused(FallsNoMore);

        if (line.Amount == newAmount) return ChangeResult.Unchanged;

        if (firstChanged == line.StartsOn)
        {
            line.Amount = newAmount;
        }
        else
        {
            var copy = new PlannedLine
            {
                PoolId = line.PoolId,
                Kind = line.Kind,
                Name = line.Name,
                Amount = newAmount,
                Currency = line.Currency,
                StartsOn = firstChanged,
                IntervalMonths = line.IntervalMonths,
                EndsOn = line.EndsOn,
                CreatedAt = timeProvider.GetUtcNow().UtcDateTime
            };

            copy.Shares.AddRange(line.Shares.Select(share => new PlannedLineShare { PlotId = share.PlotId, Parts = share.Parts }));
            context.PlannedLines.Add(copy);

            line.EndsOn = firstChanged.AddDays(-1);
        }

        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan, line.Shares.Select(share => share.Plot?.PoolId ?? line.PoolId).Append(line.PoolId));

        return ChangeResult.Stored;
    }

    /// <summary>
    /// Deletes a line with its shares and the record rules that lead to it; the records that paid it are as
    /// they started again. Every statement of it names the line as one the user may change (D55), so a line
    /// that is gone or not the user's loses nothing and is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> DeleteAsync(int lineId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var lines = context.PlannedLines.EditableBy(userId).Where(line => line.Id == lineId);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        // Read before the shares go with their line: the pools the deletion touches, for the notice alone.
        var place = await lines.Select(line => new { line.PoolId, PlotPoolIds = line.Shares.Select(share => share.Plot!.PoolId).ToList() }).SingleOrDefaultAsync(token);

        await UserData.DeleteLinksToLinesAsync(context, lines, token);
        var deleted = await lines.ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        if (deleted == 0 || place is null) return ChangeResult.Gone;

        changes.Notify(_whatADeletionChanges, [place.PoolId, .. place.PlotPoolIds]);

        return ChangeResult.Stored;
    }

    /// <summary>
    /// A line of a pool as the input says it, with its shares, for whoever adds it to a context: this
    /// service, and "Plan this", which makes a line and gives it its records in one change. The input has
    /// been checked (<see cref="PlannedLineInput.Refusal(PlannedLineKind)"/>).
    /// </summary>
    internal static PlannedLine NewLine(int poolId, PlannedLineKind kind, PlannedLineInput input, DateTime now)
    {
        var line = new PlannedLine
        {
            PoolId = poolId,
            Kind = kind,
            Name = input.Name.Trim(),
            Amount = Currencies.Round(input.Amount, input.Currency),
            Currency = input.Currency,
            StartsOn = input.StartsOn,
            IntervalMonths = input.IntervalMonths,
            EndsOn = input.EndsOn,
            CreatedAt = now
        };

        line.Shares.AddRange(input.Shares.Select(share => new PlannedLineShare { PlotId = share.PlotId, Parts = share.Parts }));

        return line;
    }

    // Whether the line is as the input says it, its shares apart.
    private static bool IsAs(PlannedLine line, PlannedLineInput input, string name, decimal amount) =>
        line.Name == name
        && line.Amount == amount
        && line.Currency == input.Currency
        && line.StartsOn == input.StartsOn
        && line.IntervalMonths == input.IntervalMonths
        && line.EndsOn == input.EndsOn;

    // Whether the shares sent are the shares the user was shown: the same plots with the same weights.
    private static bool IsDividedAs(List<PlannedLineShare> shown, IReadOnlyList<PlannedShareInput> sent) =>
        shown.Count == sent.Count && shown.TrueForAll(share => sent.Any(wanted => wanted.PlotId == share.PlotId && wanted.Parts == share.Parts));

    // Every share of a line is loaded, since the parts of all of them decide what each comes to, as the
    // projection has them. What the user sees of the line is then said by Summaries: its pool, and the parts
    // of the plots, where the user has access to them.
    private static async Task<List<LineSummary>> LoadAsync(AllotmentDbContext context, int userId, Func<IQueryable<PlannedLine>, IQueryable<PlannedLine>> filter, CancellationToken token)
    {
        var lines = await filter(context.PlannedLines.AsNoTracking().VisibleTo(userId))
            .Include(line => line.Shares)
            .OrderBy(line => line.Name)
            .ThenBy(line => line.StartsOn)
            .ThenBy(line => line.Id)
            .AsSplitQuery()
            .ToListAsync(token);

        var seenPools = await Summaries.SeenPoolsAsync(context, userId, [.. lines.Select(line => line.PoolId).Distinct()], token);
        var seenPlots = await Summaries.SeenPlotsAsync(context, userId, [.. lines.SelectMany(line => line.Shares).Select(share => share.PlotId).Distinct()], token);

        return [.. lines.Select(line => Summaries.Of(line, seenPools.GetValueOrDefault(line.PoolId), seenPlots))];
    }
}