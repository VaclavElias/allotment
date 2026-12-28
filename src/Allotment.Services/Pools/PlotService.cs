namespace Allotment.Services;

/// <summary>
/// Reads, creates, changes and deletes the plots of the pools the signed-in user has access to. A plot is
/// changed by its pool's owner and editors. Every change says how it ended (D53) and tells once what it
/// touched (D54): a name and a colour concern every pool, since a line, a rule and a record of another pool
/// show them, and so does a deletion, which takes what of other pools reached into the plot.
/// </summary>
public class PlotService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider, Today today)
{
    // What a plot takes with it: the rules that gave to it and the shares that went out of it, of whichever
    // pool, and the explanations of the records that were given to it.
    private static readonly DataChange[] _whatADeletionChanges = [DataChange.Plots, DataChange.Plan, DataChange.Records];

    /// <summary>
    /// Returns a plot of a pool the user has access to, with what it says of that pool and whether the user
    /// may change it, or null when it is gone or not the user's to see.
    /// </summary>
    public async Task<PlotSummary?> GetAsync(int plotId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var plot = await context.Plots.AsNoTracking()
            .VisibleTo(userId)
            .Include(plot => plot.Pool!)
            .ThenInclude(pool => pool.Members.Where(member => member.UserId == userId))
            .SingleOrDefaultAsync(plot => plot.Id == plotId, token);

        return plot?.Pool is { } pool ? Summaries.Of(plot, pool, Summaries.RoleIn(pool, userId)) : null;
    }

    /// <summary>
    /// Returns the plots the user may change, of every pool, each with its pool's name: the plots a
    /// commitment's share or a rule can be put into. They come pool by pool, in the pools' and the plots' own order.
    /// </summary>
    public async Task<List<PlotSummary>> GetEditablePlotsAsync(CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var plots = await context.Plots.AsNoTracking()
            .EditableBy(userId)
            .Include(plot => plot.Pool!)
            .ThenInclude(pool => pool.Members.Where(member => member.UserId == userId))
            .ToListAsync(token);

        return [.. plots
            .OrderBy(plot => Access.PositionFor(plot.Pool!, userId))
            .ThenBy(plot => plot.PoolId)
            .ThenBy(plot => plot.Position)
            .ThenBy(plot => plot.Id)
            .Select(plot => Summaries.Of(plot, plot.Pool!, Summaries.RoleIn(plot.Pool!, userId)))];
    }

    /// <summary>
    /// Counts for each plot of a pool the user sees what uses it: the commitments that go out of it, the
    /// allotments that give to it and the records that are given to it or pay a commitment out of it, of
    /// whichever pool, as far as the user sees them. A record is counted as the search by "plot:" finds it.
    /// </summary>
    public async Task<Dictionary<int, PlotUse>> GetUsesAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var lines = context.PlannedLines.VisibleTo(userId);
        var rules = context.AllotmentRules.VisibleTo(userId);
        var records = context.Records.VisibleTo(userId);

        var uses = await context.Plots.AsNoTracking()
            .VisibleTo(userId)
            .Where(plot => plot.PoolId == poolId)
            .Select(plot => new
            {
                plot.Id,
                Commitments = lines.Count(line => line.Shares.Any(share => share.PlotId == plot.Id)),
                Allotments = rules.Count(rule => rule.PlotId == plot.Id),
                Records = records.Count(record => record.Shares.Any(share => share.PlotId == plot.Id)
                    || (record.Line != null && record.Line.Shares.Any(share => share.PlotId == plot.Id)))
            })
            .ToListAsync(token);

        return uses.ToDictionary(use => use.Id, use => new PlotUse(use.Commitments, use.Allotments, use.Records));
    }

    /// <summary>
    /// Counts what goes with a plot when it is deleted, for the question that is asked first: the commitments
    /// that go out of it alone, and the rules that give to it. Null when the plot is gone or not the user's to change.
    /// </summary>
    public async Task<DeletionCounts?> GetDeletionCountsAsync(int plotId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == plotId, token)) return null;

        var lines = await context.PlannedLines.CountAsync(line => line.Shares.Any() && line.Shares.All(share => share.PlotId == plotId), token);
        var rules = await context.AllotmentRules.CountAsync(rule => rule.PlotId == plotId, token);

        return new DeletionCounts(1, lines, rules);
    }

    /// <summary>
    /// Creates a plot, last in its pool, and says its id. It starts in the current month, or in the pool's
    /// first where that is later, with nothing in it. A name that is empty or too long is refused with a
    /// sentence, and a pool that is gone or not the user's to change is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> CreateAsync(int poolId, string name, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (TypedText.Refusal(name, Plot.NameMaxLength, "plot name") is { } refusal) return ChangeResult.Refused(refusal);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.AsNoTracking().EditableBy(userId).SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        if (pool is null) return ChangeResult.Gone;

        var thisMonth = today.Month;
        var lastPosition = await context.Plots.Where(plot => plot.PoolId == poolId).MaxAsync(plot => (int?)plot.Position, token) ?? 0;

        var plot = new Plot
        {
            PoolId = poolId,
            Name = name.Trim(),
            StartsOn = pool.StartsOn > thisMonth ? pool.StartsOn : thisMonth,
            Position = lastPosition + 1,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        context.Plots.Add(plot);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plots, poolId);

        return ChangeResult.Made(plot.Id);
    }

    /// <summary>
    /// Renames a plot. A name that is empty or too long is refused with a sentence, and a plot that is gone
    /// or not the user's to change is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> RenameAsync(int plotId, string name, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (TypedText.Refusal(name, Plot.NameMaxLength, "plot name") is { } refusal) return ChangeResult.Refused(refusal);

        var trimmedName = name.Trim();

        return await ChangeAsync(userId, plotId, (plot, _) => plot.Name = trimmedName, _ => ChangeNotice.Of(DataChange.Plots), token);
    }

    /// <summary>
    /// Gives a plot its colour, or takes it away with <c>null</c>. A plot that is gone or not the user's to
    /// change is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> SetColourAsync(int plotId, Colour? colour, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        return await ChangeAsync(userId, plotId, (plot, _) => plot.Colour = colour, _ => ChangeNotice.Of(DataChange.Plots), token);
    }

    /// <summary>
    /// Says in which month the plot starts and what it holds at the start of it, in its pool's currency.
    /// A plot that is gone or not the user's to change is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> SetOpeningAsync(int plotId, Month startsOn, decimal openingBalance, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        return await ChangeAsync(
            userId,
            plotId,
            (plot, currency) =>
            {
                plot.StartsOn = startsOn;
                plot.OpeningBalance = Currencies.Round(openingBalance, currency);
            },
            plot => ChangeNotice.Of(DataChange.Plan, plot.PoolId),
            token);
    }

    /// <summary>
    /// Says what the plot saves towards and the month to hold it by, or with two nulls that it saves towards
    /// nothing. A target that is not above zero once it is rounded is refused with a sentence, and a plot
    /// that is gone or not the user's to change is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> SetTargetAsync(int plotId, decimal? target, Month? targetMonth, CancellationToken token = default)
    {
        if (target is null != targetMonth is null)
        {
            throw new ArgumentException("A target has an amount and a month, or neither.", nameof(target));
        }

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var plot = await context.Plots.EditableBy(userId).Include(plot => plot.Pool).SingleOrDefaultAsync(plot => plot.Id == plotId, token);

        if (plot?.Pool is null) return ChangeResult.Gone;

        var rounded = target is { } amount ? Currencies.Round(amount, plot.Pool.Currency) : (decimal?)null;

        if (rounded <= 0) return ChangeResult.Refused("A target is more than zero.");

        if (plot.Target == rounded && plot.TargetMonth == targetMonth) return ChangeResult.Unchanged;

        plot.Target = rounded;
        plot.TargetMonth = targetMonth;
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan, plot.PoolId);

        return ChangeResult.Stored;
    }

    /// <summary>
    /// Deletes a plot with the rules that give to it and the shares that go out of it; a commitment left with
    /// no share goes too, and a record left with none is as it started again. Every statement of it names
    /// the plot as one the user may change (D55), so a plot that is gone or not the user's loses nothing
    /// and is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> DeleteAsync(int plotId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var plots = context.Plots.EditableBy(userId).Where(plot => plot.Id == plotId);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        await UserData.DeleteLinksToPlotsAsync(context, plots, token);
        var deleted = await plots.ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        if (deleted == 0) return ChangeResult.Gone;

        changes.Notify(_whatADeletionChanges);

        return ChangeResult.Stored;
    }

    // Changes a plot the user may change, with the currency of its pool at hand for rounding, and tells what
    // the caller says of it. A plot that is as asked already is not written and tells nobody.
    private async Task<ChangeResult> ChangeAsync(int userId, int plotId, Action<Plot, string> change, Func<Plot, ChangeNotice> notice, CancellationToken token)
    {
        await using var context = await contextFactory.CreateDbContextAsync(token);

        var plot = await context.Plots.EditableBy(userId).Include(plot => plot.Pool).SingleOrDefaultAsync(plot => plot.Id == plotId, token);

        if (plot?.Pool is null) return ChangeResult.Gone;

        change(plot, plot.Pool.Currency);

        if (context.Entry(plot).State == EntityState.Unchanged) return ChangeResult.Unchanged;

        await context.SaveChangesAsync(token);

        changes.Notify(notice(plot));

        return ChangeResult.Stored;
    }
}