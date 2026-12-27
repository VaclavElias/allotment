namespace Allotment.Services;

/// <summary>
/// Lists the pools the signed-in user owns or is a member of, each with the user's
/// <see cref="PoolSummary.Role"/>, creates one, and renames, colours and deletes the user's own. Every change
/// says how it ended (D53) and tells once what it touched (D54): a name and a colour concern every pool,
/// since other pools' pages show them, and so does a deletion, which takes what of other pools reached in.
/// </summary>
public class PoolService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider, Today today)
{
    // What a pool takes with it: its plots, the lines and rules of other pools that reach into them, and the
    // explanations of records that were given to them.
    private static readonly DataChange[] _whatADeletionChanges = [DataChange.Pools, DataChange.Plots, DataChange.Plan, DataChange.Records];

    /// <summary>
    /// Returns the user's pools and those shared with the user, in the user's order.
    /// </summary>
    public async Task<List<PoolSummary>> GetPoolsAsync(CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pools = await context.Pools.AsNoTracking()
            .VisibleTo(userId)
            .WithMembershipOf(userId)
            .ToListAsync(token);

        return [.. Access.InTheUsersOrder(pools, userId).Select(pool => Summaries.Of(pool, userId))];
    }

    /// <summary>
    /// Returns a pool the user owns or is a member of, with its plots in their order, or null when it is gone
    /// or not shared with the user.
    /// </summary>
    public async Task<PoolSummary?> GetAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.AsNoTracking()
            .VisibleTo(userId)
            .WithMembershipOf(userId)
            .Include(pool => pool.Plots.OrderBy(plot => plot.Position).ThenBy(plot => plot.Id))
            .AsSplitQuery()
            .SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        return pool is null ? null : Summaries.Of(pool, userId);
    }

    /// <summary>
    /// Counts what goes with a pool when it is deleted, for the question its owner is asked first. Null when
    /// the pool is gone or somebody else's.
    /// </summary>
    public async Task<DeletionCounts?> GetDeletionCountsAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.OwnedBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return null;

        // A commitment of another pool goes too when every share of it is in a plot of this one.
        var plots = await context.Plots.CountAsync(plot => plot.PoolId == poolId, token);
        var lines = await context.PlannedLines.CountAsync(line => line.PoolId == poolId || (line.Shares.Any() && line.Shares.All(share => share.Plot!.PoolId == poolId)), token);
        var rules = await context.AllotmentRules.CountAsync(rule => rule.PoolId == poolId || rule.Plot!.PoolId == poolId, token);
        var accounts = await context.BankAccounts.CountAsync(account => account.PoolId == poolId, token);
        var records = await context.Records.CountAsync(record => record.BankAccount!.PoolId == poolId, token);

        return new DeletionCounts(plots, lines, rules, accounts, records);
    }

    /// <summary>
    /// Creates a pool in a currency, last in the user's order, and says its id. Its plan starts in the current
    /// month with nothing. A name that is empty or too long is refused with a sentence, and so is a currency
    /// that is not offered.
    /// </summary>
    public async Task<ChangeResult> CreateAsync(string name, string currency, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if ((TypedText.Refusal(name, Pool.NameMaxLength, "pool name") ?? Currencies.Refusal(currency)) is { } refusal) return ChangeResult.Refused(refusal);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = new Pool
        {
            OwnerId = userId,
            Name = name.Trim(),
            Currency = currency,
            StartsOn = today.Month,
            Position = await Access.NextPositionAsync(context, userId, token),
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        context.Pools.Add(pool);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Pools, pool.Id);

        return ChangeResult.Made(pool.Id);
    }

    /// <summary>
    /// Renames a pool, which only its owner does. A name that is empty or too long is refused with a sentence,
    /// and a pool that is gone or somebody else's is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> RenameAsync(int poolId, string name, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (TypedText.Refusal(name, Pool.NameMaxLength, "pool name") is { } refusal) return ChangeResult.Refused(refusal);

        var trimmedName = name.Trim();

        return await ChangeOwnAsync(userId, poolId, pool => pool.Name == trimmedName, pool => pool.Name = trimmedName, token);
    }

    /// <summary>
    /// Gives a pool its colour, or takes it away with <c>null</c>, which only its owner does. A pool that is
    /// gone or somebody else's is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> SetColourAsync(int poolId, Colour? colour, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        return await ChangeOwnAsync(userId, poolId, pool => pool.Colour == colour, pool => pool.Colour = colour, token);
    }

    /// <summary>
    /// Says in which month the pool's plan starts and what the pool has unallotted at the start of it, which
    /// its owner and its editors do. A pool that is gone or not the user's to change is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> SetOpeningAsync(int poolId, Month startsOn, decimal openingRemainder, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.EditableBy(userId).SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        if (pool is null) return ChangeResult.Gone;

        var remainder = Currencies.Round(openingRemainder, pool.Currency);

        if (pool.StartsOn == startsOn && pool.OpeningRemainder == remainder) return ChangeResult.Unchanged;

        pool.StartsOn = startsOn;
        pool.OpeningRemainder = remainder;
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Plan, poolId);

        return ChangeResult.Stored;
    }

    /// <summary>
    /// Starts a pool's plan again from a month, with what is really there at the start of it: what the pool
    /// has unallotted, and what each plot that is named holds. Its owner and its editors do this. A plot that
    /// is not named, and one that starts after that month, keeps its start and its balance. A pool that is
    /// gone or not the user's to change is <see cref="ChangeOutcome.Gone"/>, and one that stands so already
    /// is not written.
    /// </summary>
    public async Task<ChangeResult> StartAgainAsync(int poolId, Month month, decimal remainder, IReadOnlyDictionary<int, decimal> balances, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(balances);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.EditableBy(userId).Include(pool => pool.Plots).SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        if (pool is null) return ChangeResult.Gone;

        pool.StartsOn = month;
        pool.OpeningRemainder = Currencies.Round(remainder, pool.Currency);

        foreach (var plot in pool.Plots)
        {
            if (plot.StartsOn > month || !balances.TryGetValue(plot.Id, out var balance)) continue;

            plot.StartsOn = month;
            plot.OpeningBalance = Currencies.Round(balance, pool.Currency);
        }

        // The pool and its plots are one save: nothing of it is written where every one stands so already.
        if (await context.SaveChangesAsync(token) == 0) return ChangeResult.Unchanged;

        changes.Notify(DataChange.Plan, poolId);

        return ChangeResult.Stored;
    }

    /// <summary>
    /// Deletes a pool with everything in it, which only its owner does: its plots, its planned lines, its rules,
    /// its accounts with their records, its members, and what of other pools reaches into its plots and its
    /// lines. Every statement of it names the pool as the owner's (D55), so a pool that is gone or somebody
    /// else's loses nothing and is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> DeleteAsync(int poolId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pools = context.Pools.OwnedBy(userId).Where(pool => pool.Id == poolId);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        await UserData.DeleteLinksToPoolsAsync(context, pools, token);
        var deleted = await pools.ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        if (deleted == 0) return ChangeResult.Gone;

        changes.Notify(_whatADeletionChanges);

        return ChangeResult.Stored;
    }

    // What only a pool's owner changes: its name and its colour, which other pools' pages show too, so the
    // notice names no pool. A pool that is as asked already is not written.
    private async Task<ChangeResult> ChangeOwnAsync(int userId, int poolId, Func<Pool, bool> isAsAsked, Action<Pool> change, CancellationToken token)
    {
        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.OwnedBy(userId).SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        if (pool is null) return ChangeResult.Gone;

        if (isAsAsked(pool)) return ChangeResult.Unchanged;

        change(pool);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Pools);

        return ChangeResult.Stored;
    }
}