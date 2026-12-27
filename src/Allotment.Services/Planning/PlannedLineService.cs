namespace Allotment.Services;

/// <summary>
/// Reads, creates, changes and deletes the planned lines, the incomes and the commitments, of the pools the
/// signed-in user has access to. A line is changed by its pool's owner and editors, and a share is put only
/// into a plot the user may change too.
/// </summary>
public class PlannedLineService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider)
{
    /// <summary>
    /// The longest interval a schedule takes: ten years.
    /// </summary>
    public const int MaxIntervalMonths = 120;

    /// <summary>
    /// Returns the lines of a pool the user has access to, and the commitments of other pools that go out of
    /// one of its plots, by name. Each line has the shares the user sees, each with its plot and its
    /// <see cref="PlannedLineShare.Amount"/>.
    /// </summary>
    public async Task<List<PlannedLine>> GetPoolLinesAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.VisibleTo(userId).AnyAsync(pool => pool.Id == poolId, token)) return [];

        return await LoadAsync(context, userId, lines => lines.Where(line => line.PoolId == poolId || line.Shares.Any(share => share.Plot!.PoolId == poolId)), token);
    }

    /// <summary>
    /// Returns the commitments that go out of a plot the user has access to, by name, each with the shares
    /// the user sees.
    /// </summary>
    public async Task<List<PlannedLine>> GetPlotLinesAsync(int plotId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Plots.VisibleTo(userId).AnyAsync(plot => plot.Id == plotId, token)) return [];

        return await LoadAsync(context, userId, lines => lines.Where(line => line.Shares.Any(share => share.PlotId == plotId)), token);
    }

    /// <summary>
    /// Creates an income or a commitment in a pool. Returns null when the pool is gone or not the user's to
    /// change, or when a share names a plot the user may not change.
    /// </summary>
    public async Task<PlannedLine?> CreateAsync(int poolId, PlannedLineKind kind, PlannedLineInput input, CancellationToken token = default)
    {
        var name = Check(input);
        CheckShares(kind, input);

        var userId = await currentUser.GetIdForCreatingAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return null;

        var plotIds = input.Shares.Select(share => share.PlotId).ToList();
        var editablePlots = await context.Plots.EditableBy(userId).CountAsync(plot => plotIds.Contains(plot.Id), token);

        if (editablePlots != plotIds.Count) return null;

        var line = new PlannedLine
        {
            PoolId = poolId,
            Kind = kind,
            Name = name,
            Amount = Currencies.Round(input.Amount, input.Currency),
            Currency = input.Currency,
            StartsOn = input.StartsOn,
            IntervalMonths = input.IntervalMonths,
            EndsOn = input.EndsOn,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        line.Shares.AddRange(input.Shares.Select(share => new PlannedLineShare { PlotId = share.PlotId, Parts = share.Parts }));

        context.PlannedLines.Add(line);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan);

        return line;
    }

    /// <summary>
    /// Changes a line: its name, its amount, its schedule and its shares. The shares in plots the user may not
    /// change stay as they are. A line that is gone or not the user's to change is left alone, and so is one
    /// whose new shares name a plot the user may not change.
    /// </summary>
    public async Task UpdateAsync(int lineId, PlannedLineInput input, CancellationToken token = default)
    {
        var name = Check(input);

        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var line = await context.PlannedLines.EditableBy(userId).Include(line => line.Shares).SingleOrDefaultAsync(line => line.Id == lineId, token);

        if (line is null) return;

        CheckShares(line.Kind, input);

        var plotIds = line.Shares.Select(share => share.PlotId).Union(input.Shares.Select(share => share.PlotId)).ToList();
        var editablePlotIds = await context.Plots.EditableBy(userId).Where(plot => plotIds.Contains(plot.Id)).Select(plot => plot.Id).ToListAsync(token);

        if (input.Shares.Any(share => !editablePlotIds.Contains(share.PlotId))) return;

        line.Name = name;
        line.Amount = Currencies.Round(input.Amount, input.Currency);
        line.Currency = input.Currency;
        line.StartsOn = input.StartsOn;
        line.IntervalMonths = input.IntervalMonths;
        line.EndsOn = input.EndsOn;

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

        changes.Notify(DataChange.Plan);
    }

    /// <summary>
    /// Gives a line another amount from a date on, and keeps what was planned before it: the line ends on the
    /// day before it next falls, and a copy with the new amount begins there. A line that has not fallen yet
    /// by that date only takes the new amount. One that falls no more, is gone or is not the user's to change
    /// is left alone.
    /// </summary>
    public async Task ChangeFromAsync(int lineId, DateOnly from, decimal amount, CancellationToken token = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var line = await context.PlannedLines.EditableBy(userId).Include(line => line.Shares).SingleOrDefaultAsync(line => line.Id == lineId, token);

        if (line is null) return;

        var schedule = new Schedule(line.StartsOn, line.IntervalMonths, line.EndsOn);
        var next = schedule.NextFrom(Month.Of(from));

        if (next < from)
        {
            next = schedule.NextFrom(Month.Of(from).AddMonths(1));
        }

        if (next is not { } firstChanged) return;

        var newAmount = Currencies.Round(amount, line.Currency);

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

        changes.Notify(DataChange.Plan);
    }

    /// <summary>
    /// Deletes a line with its shares and the record rules that lead to it; the records that paid it are
    /// unexplained again. One that is gone or not the user's to change is left alone.
    /// </summary>
    public async Task DeleteAsync(int lineId, CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var lines = context.PlannedLines.EditableBy(userId).Where(line => line.Id == lineId);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        await UserData.DeleteLinksToLinesAsync(context, lines, token);
        var deleted = await lines.ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        if (deleted > 0) changes.Notify(DataChange.Plan);
    }

    // What every line must hold to, whatever its kind. Returns the name, trimmed.
    private static string Check(PlannedLineInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var name = RequiredText.Trim(input.Name, PlannedLine.NameMaxLength, "line name");

        if (input.Amount <= 0)
        {
            throw new ArgumentException("A planned line has an amount above zero.", nameof(input));
        }

        if (!Currencies.IsKnown(input.Currency))
        {
            throw new ArgumentException($"'{input.Currency}' is not a currency Allotment offers. Use one of Currencies.Codes.", nameof(input));
        }

        if (input.IntervalMonths is < 0 or > MaxIntervalMonths)
        {
            throw new ArgumentException($"A line falls once, which is an interval of 0, or every 1 to {MaxIntervalMonths} months.", nameof(input));
        }

        if (input.EndsOn < input.StartsOn)
        {
            throw new ArgumentException("A line's last date is not before its first.", nameof(input));
        }

        if (input.Shares.Any(share => share.Parts <= 0))
        {
            throw new ArgumentException("Every share has parts above zero.", nameof(input));
        }

        if (input.Shares.Select(share => share.PlotId).Distinct().Count() != input.Shares.Count)
        {
            throw new ArgumentException("A plot has one share of a line at most.", nameof(input));
        }

        return name;
    }

    private static void CheckShares(PlannedLineKind kind, PlannedLineInput input)
    {
        if (kind == PlannedLineKind.Income && input.Shares.Count > 0)
        {
            throw new ArgumentException("An income comes into its pool and has no shares.", nameof(input));
        }

        if (kind == PlannedLineKind.Commitment && input.Shares.Count == 0)
        {
            throw new ArgumentException("A commitment goes out of at least one plot.", nameof(input));
        }
    }

    // A share's amount is worked out from all the parts of its line, in the order of the plots' ids, as the
    // projection has them, and only then are the shares the user does not see left out.
    private static async Task<List<PlannedLine>> LoadAsync(AllotmentDbContext context, int userId, Func<IQueryable<PlannedLine>, IQueryable<PlannedLine>> filter, CancellationToken token)
    {
        var visiblePoolIds = await context.Pools.VisibleTo(userId).Select(pool => pool.Id).ToListAsync(token);

        var lines = await filter(context.PlannedLines.AsNoTracking().VisibleTo(userId))
            .Include(line => line.Shares.OrderBy(share => share.PlotId))
            .ThenInclude(share => share.Plot)
            .OrderBy(line => line.Name)
            .ThenBy(line => line.StartsOn)
            .ThenBy(line => line.Id)
            .AsSplitQuery()
            .ToListAsync(token);

        foreach (var line in lines.Where(line => line.Shares.Count > 0))
        {
            var amounts = Shares.Split(line.Amount, [.. line.Shares.Select(share => share.Parts)], line.Currency);

            for (var index = 0; index < line.Shares.Count; index++)
            {
                line.Shares[index].Amount = amounts[index];
            }

            line.Shares.RemoveAll(share => !visiblePoolIds.Contains(share.Plot!.PoolId));
        }

        return lines;
    }
}