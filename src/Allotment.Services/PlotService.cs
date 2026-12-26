namespace Allotment.Services;

/// <summary>
/// Reads, creates, changes and deletes the plots of the pools the signed-in user has access to. A plot is
/// changed by its pool's owner and editors.
/// </summary>
public class PlotService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider)
{
    /// <summary>
    /// Returns a plot of a pool the user has access to, with that pool and the user's <see cref="Pool.Role"/>
    /// in it, or null when it is gone or not the user's to see.
    /// </summary>
    public async Task<Plot?> GetAsync(int plotId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var plot = await context.Plots.AsNoTracking()
            .VisibleTo(userId)
            .Include(plot => plot.Pool!)
            .ThenInclude(pool => pool.Members.Where(member => member.UserId == userId))
            .SingleOrDefaultAsync(plot => plot.Id == plotId, token);

        if (plot?.Pool is { } pool) Access.SetRoles([pool], userId);

        return plot;
    }

    /// <summary>
    /// Returns the plots the user may change, of every pool, each with its pool: the plots a commitment's
    /// share or a rule can be put into. They come pool by pool, in the pools' and the plots' own order.
    /// </summary>
    public async Task<List<Plot>> GetEditablePlotsAsync(CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var plots = await context.Plots.AsNoTracking()
            .EditableBy(userId)
            .Include(plot => plot.Pool!)
            .ThenInclude(pool => pool.Members.Where(member => member.UserId == userId))
            .ToListAsync(token);

        Access.SetRoles(plots.Select(plot => plot.Pool!).Distinct(), userId);

        return [.. plots
            .OrderBy(plot => Access.PositionFor(plot.Pool!, userId))
            .ThenBy(plot => plot.PoolId)
            .ThenBy(plot => plot.Position)
            .ThenBy(plot => plot.Id)];
    }

    /// <summary>
    /// Counts for each plot of a pool the user sees what uses it: the commitments that go out of it, the
    /// allotments that give to it and the records that are given to it or pay a commitment out of it, of
    /// whichever pool, as far as the user sees them. A record is counted as the search by "plot:" finds it.
    /// </summary>
    public async Task<Dictionary<int, PlotUse>> GetUsesAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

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
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == plotId, token)) return null;

        var lines = await context.PlannedLines.CountAsync(line => line.Shares.Any() && line.Shares.All(share => share.PlotId == plotId), token);
        var rules = await context.AllotmentRules.CountAsync(rule => rule.PlotId == plotId, token);

        return new DeletionCounts(1, lines, rules);
    }

    /// <summary>
    /// Creates a plot, last in its pool. It starts in the current month, or in the pool's first where that is
    /// later, with nothing in it. Returns null when the pool is gone or not the user's to change.
    /// </summary>
    public async Task<Plot?> CreateAsync(int poolId, string name, CancellationToken token = default)
    {
        var trimmedName = RequiredText.Trim(name, Plot.NameMaxLength, "plot name");
        var userId = await currentUser.GetIdForCreatingAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.AsNoTracking().EditableBy(userId).SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        if (pool is null) return null;

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var thisMonth = Month.Of(DateOnly.FromDateTime(now));
        var lastPosition = await context.Plots.Where(plot => plot.PoolId == poolId).MaxAsync(plot => (int?)plot.Position, token) ?? 0;

        var plot = new Plot
        {
            PoolId = poolId,
            Name = trimmedName,
            StartsOn = pool.StartsOn > thisMonth ? pool.StartsOn : thisMonth,
            Position = lastPosition + 1,
            CreatedAt = now
        };

        context.Plots.Add(plot);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plots);

        return plot;
    }

    /// <summary>
    /// Renames a plot. One that is gone or not the user's to change is left alone.
    /// </summary>
    public async Task RenameAsync(int plotId, string name, CancellationToken token = default)
    {
        var trimmedName = RequiredText.Trim(name, Plot.NameMaxLength, "plot name");

        await ChangeAsync(plotId, (plot, _) => plot.Name = trimmedName, DataChange.Plots, token);
    }

    /// <summary>
    /// Gives a plot its colour, or takes it away with <c>null</c>. A plot that is gone or not the user's to
    /// change is left alone.
    /// </summary>
    public Task SetColourAsync(int plotId, Colour? colour, CancellationToken token = default) =>
        ChangeAsync(plotId, (plot, _) => plot.Colour = colour, DataChange.Plots, token);

    /// <summary>
    /// Says in which month the plot starts and what it holds at the start of it, in its pool's currency.
    /// A plot that is gone or not the user's to change is left alone.
    /// </summary>
    public Task SetOpeningAsync(int plotId, Month startsOn, decimal openingBalance, CancellationToken token = default) =>
        ChangeAsync(
            plotId,
            (plot, currency) =>
            {
                plot.StartsOn = startsOn;
                plot.OpeningBalance = Currencies.Round(openingBalance, currency);
            },
            DataChange.Plan,
            token);

    /// <summary>
    /// Says what the plot saves towards and the month to hold it by, or with two nulls that it saves towards
    /// nothing. A plot that is gone or not the user's to change is left alone.
    /// </summary>
    public Task SetTargetAsync(int plotId, decimal? target, Month? targetMonth, CancellationToken token = default)
    {
        if (target is null != targetMonth is null)
        {
            throw new ArgumentException("A target has an amount and a month, or neither.", nameof(target));
        }

        if (target <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(target), target, "A target is more than zero.");
        }

        return ChangeAsync(
            plotId,
            (plot, currency) =>
            {
                plot.Target = target is { } amount ? Currencies.Round(amount, currency) : null;
                plot.TargetMonth = targetMonth;
            },
            DataChange.Plan,
            token);
    }

    /// <summary>
    /// Deletes a plot with the rules that give to it and the shares that go out of it; a commitment left with
    /// no share goes too, and a record left with none is unexplained again. A plot that is gone or not the
    /// user's to change is left alone.
    /// </summary>
    public async Task DeleteAsync(int plotId, CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Plots.EditableBy(userId).AnyAsync(plot => plot.Id == plotId, token)) return;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        await UserData.DeleteLinksToPlotsAsync(context, context.Plots.Where(plot => plot.Id == plotId), token);
        await context.Plots.Where(plot => plot.Id == plotId).ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Plots);
    }

    // Changes a plot the user may change, with the currency of its pool at hand for rounding. A plot that is
    // gone or not the user's to change is left alone without an error: the page is simply out of date.
    private async Task ChangeAsync(int plotId, Action<Plot, string> change, DataChange kind, CancellationToken token)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var plot = await context.Plots.EditableBy(userId).Include(plot => plot.Pool).SingleOrDefaultAsync(plot => plot.Id == plotId, token);

        if (plot?.Pool is null) return;

        change(plot, plot.Pool.Currency);
        await context.SaveChangesAsync(token);

        changes.Notify(kind);
    }
}