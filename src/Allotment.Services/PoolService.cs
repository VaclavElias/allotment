namespace Allotment.Services;

/// <summary>
/// Lists the pools the signed-in user owns or is a member of, each with the user's <see cref="Pool.Role"/>,
/// creates one, and renames, colours and deletes the user's own.
/// </summary>
public class PoolService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider)
{
    /// <summary>
    /// Returns the user's pools and those shared with the user, in the user's order.
    /// </summary>
    public async Task<List<Pool>> GetPoolsAsync(CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pools = await context.Pools.AsNoTracking()
            .VisibleTo(userId)
            .WithMembershipOf(userId)
            .ToListAsync(token);

        Access.SetRoles(pools, userId);

        // A shared pool's place is the member's own, so the order is made here and not by the database.
        return [.. pools.OrderBy(pool => Access.PositionFor(pool, userId)).ThenBy(pool => pool.Id)];
    }

    /// <summary>
    /// Returns a pool the user owns or is a member of, with its plots in their order, or null when it is gone
    /// or not shared with the user.
    /// </summary>
    public async Task<Pool?> GetAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.AsNoTracking()
            .VisibleTo(userId)
            .WithMembershipOf(userId)
            .Include(pool => pool.Plots.OrderBy(plot => plot.Position).ThenBy(plot => plot.Id))
            .AsSplitQuery()
            .SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        if (pool is not null) Access.SetRoles([pool], userId);

        return pool;
    }

    /// <summary>
    /// Counts what goes with a pool when it is deleted, for the question its owner is asked first. Null when
    /// the pool is gone or somebody else's.
    /// </summary>
    public async Task<DeletionCounts?> GetDeletionCountsAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.OwnedBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return null;

        // A commitment of another pool goes too when every share of it is in a plot of this one.
        var plots = await context.Plots.CountAsync(plot => plot.PoolId == poolId, token);
        var lines = await context.PlannedLines.CountAsync(line => line.PoolId == poolId || (line.Shares.Any() && line.Shares.All(share => share.Plot!.PoolId == poolId)), token);
        var rules = await context.AllotmentRules.CountAsync(rule => rule.PoolId == poolId || rule.Plot!.PoolId == poolId, token);
        var accounts = await context.Accounts.CountAsync(account => account.PoolId == poolId, token);
        var records = await context.Records.CountAsync(record => record.Account!.PoolId == poolId, token);

        return new DeletionCounts(plots, lines, rules, accounts, records);
    }

    /// <summary>
    /// Creates a pool in a currency, last in the user's order. Its plan starts in the current month with nothing.
    /// </summary>
    public async Task<Pool> CreateAsync(string name, string currency, CancellationToken token = default)
    {
        var trimmedName = RequiredText.Trim(name, Pool.NameMaxLength, "pool name");

        if (!Currencies.IsKnown(currency))
        {
            throw new ArgumentException($"'{currency}' is not a currency Allotment offers. Use one of Currencies.Codes.", nameof(currency));
        }

        var userId = await currentUser.GetIdForCreatingAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        var pool = new Pool
        {
            OwnerId = userId,
            Name = trimmedName,
            Currency = currency,
            StartsOn = Month.Of(DateOnly.FromDateTime(now)),
            Position = await Access.NextPositionAsync(context, userId, token),
            CreatedAt = now
        };

        context.Pools.Add(pool);
        await context.SaveChangesAsync(token);

        pool.Role = PoolRole.Owner;
        changes.Notify(DataChange.Pools);

        return pool;
    }

    /// <summary>
    /// Renames a pool, which only its owner does. A pool that is gone or somebody else's is left alone.
    /// </summary>
    public async Task RenameAsync(int poolId, string name, CancellationToken token = default)
    {
        var trimmedName = RequiredText.Trim(name, Pool.NameMaxLength, "pool name");

        await ChangeOwnAsync(poolId, pool => pool.Name = trimmedName, token);
    }

    /// <summary>
    /// Gives a pool its colour, or takes it away with <c>null</c>, which only its owner does. A pool that is
    /// gone or somebody else's is left alone.
    /// </summary>
    public Task SetColourAsync(int poolId, Colour? colour, CancellationToken token = default) =>
        ChangeOwnAsync(poolId, pool => pool.Colour = colour, token);

    /// <summary>
    /// Says in which month the pool's plan starts and what the pool has unallotted at the start of it, which
    /// its owner and its editors do. A pool that is gone or not the user's to change is left alone.
    /// </summary>
    public async Task SetOpeningAsync(int poolId, Month startsOn, decimal openingRemainder, CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.EditableBy(userId).SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        if (pool is null) return;

        pool.StartsOn = startsOn;
        pool.OpeningRemainder = Currencies.Round(openingRemainder, pool.Currency);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan);
    }

    /// <summary>
    /// Starts a pool's plan again from a month, with what is really there at the start of it: what the pool
    /// has unallotted, and what each plot that is named holds. Its owner and its editors do this. A plot that
    /// is not named, and one that starts after that month, keeps its start and its balance. A pool that is
    /// gone or not the user's to change is left alone.
    /// </summary>
    public async Task StartAgainAsync(int poolId, Month month, decimal remainder, IReadOnlyDictionary<int, decimal> balances, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(balances);

        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.EditableBy(userId).Include(pool => pool.Plots).SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        if (pool is null) return;

        pool.StartsOn = month;
        pool.OpeningRemainder = Currencies.Round(remainder, pool.Currency);

        foreach (var plot in pool.Plots)
        {
            if (plot.StartsOn > month || !balances.TryGetValue(plot.Id, out var balance)) continue;

            plot.StartsOn = month;
            plot.OpeningBalance = Currencies.Round(balance, pool.Currency);
        }

        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan);
    }

    /// <summary>
    /// Deletes a pool with everything in it, which only its owner does: its plots, its planned lines, its rules,
    /// its accounts with their records, its members, and what of other pools reaches into its plots and its
    /// lines. A pool that is gone or somebody else's is left alone.
    /// </summary>
    public async Task DeleteAsync(int poolId, CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.OwnedBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        await UserData.DeleteLinksToPoolsAsync(context, context.Pools.Where(pool => pool.Id == poolId), token);
        await context.Pools.Where(pool => pool.Id == poolId).ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Pools);
    }

    // What only a pool's owner changes. A pool that is gone or somebody else's is left alone without an error:
    // the page is simply out of date.
    private async Task ChangeOwnAsync(int poolId, Action<Pool> change, CancellationToken token)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.OwnedBy(userId).SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        if (pool is null) return;

        change(pool);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Pools);
    }
}