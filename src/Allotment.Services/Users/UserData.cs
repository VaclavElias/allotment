namespace Allotment.Services;

/// <summary>
/// Deletes what users own, for an account and for an old demo alike. Pools do not go with their owner in the
/// database, a share and a rule do not go with their plot, and a record does not go with its planned line,
/// so they are deleted here, in the order the foreign keys ask for. The caller holds the transaction.
/// </summary>
internal static class UserData
{
    /// <summary>
    /// Deletes the users' pools with everything in them, and their planning rates. The users stay, with their settings.
    /// </summary>
    internal static async Task DeleteAsync(AllotmentDbContext context, IReadOnlyCollection<int> userIds, CancellationToken token)
    {
        await DeleteLinksToPoolsAsync(context, context.Pools.Where(pool => userIds.Contains(pool.OwnerId)), token);

        await context.Pools.Where(pool => userIds.Contains(pool.OwnerId)).ExecuteDeleteAsync(token);
        await context.PlanningRates.Where(rate => userIds.Contains(rate.UserId)).ExecuteDeleteAsync(token);
    }

    /// <summary>
    /// Deletes the users with everything they own; their logins and their memberships go with them.
    /// </summary>
    internal static async Task DeleteUsersAsync(AllotmentDbContext context, IReadOnlyCollection<int> userIds, CancellationToken token)
    {
        await DeleteAsync(context, userIds, token);

        await context.Users.Where(user => userIds.Contains(user.Id)).ExecuteDeleteAsync(token);
    }

    /// <summary>
    /// Deletes what must go before the pools can: what must go before their plots and their planned lines,
    /// and their records, which the database does not delete with a pool while an import or a line holds them.
    /// </summary>
    internal static async Task DeleteLinksToPoolsAsync(AllotmentDbContext context, IQueryable<Pool> pools, CancellationToken token)
    {
        var poolIds = pools.Select(pool => pool.Id);

        await DeleteLinksToPlotsAsync(context, context.Plots.Where(plot => poolIds.Contains(plot.PoolId)), token);
        await DeleteLinksToLinesAsync(context, context.PlannedLines.Where(line => poolIds.Contains(line.PoolId)), token);
        await context.Records.Where(record => poolIds.Contains(record.BankAccount!.PoolId)).ExecuteDeleteAsync(token);
    }

    /// <summary>
    /// Deletes what must go before the plots can: the rules that give to them, the record rules that lead to
    /// them and the shares that go out of them, of other pools' lines and records too. With its last share
    /// a commitment goes, and one that keeps another share has moved, so its row is written
    /// (<see cref="LineVersion"/>). A record is as it started again: money out not explained, money in the
    /// pool's income (D67).
    /// </summary>
    internal static async Task DeleteLinksToPlotsAsync(AllotmentDbContext context, IQueryable<Plot> plots, CancellationToken token)
    {
        var plotIds = plots.Select(plot => plot.Id);
        var lineIds = await context.PlannedLineShares.Where(share => plotIds.Contains(share.PlotId)).Select(share => share.PlannedLineId).Distinct().ToListAsync(token);

        await context.AllotmentRules.Where(rule => plotIds.Contains(rule.PlotId)).ExecuteDeleteAsync(token);
        await context.RecordRules.Where(rule => plots.Any(plot => plot.Id == rule.PlotId)).ExecuteDeleteAsync(token);

        // Before its shares go, so that a record with every share in these plots is still known by them.
        await context.Records
            .Where(record => record.Shares.Any() && record.Shares.All(share => plotIds.Contains(share.PlotId)))
            .ExecuteUpdateAsync(change => change.SetProperty(record => record.Explanation, OpenRecords.StartsAs), token);
        await context.RecordShares.Where(share => plotIds.Contains(share.PlotId)).ExecuteDeleteAsync(token);

        await LineVersion.MoveAsync(context.PlannedLines.Where(line => lineIds.Contains(line.Id)), token);
        await context.PlannedLineShares.Where(share => plotIds.Contains(share.PlotId)).ExecuteDeleteAsync(token);

        var linesLeftEmpty = context.PlannedLines.Where(line => lineIds.Contains(line.Id) && !line.Shares.Any());

        await DeleteLinksToLinesAsync(context, linesLeftEmpty, token);
        await linesLeftEmpty.ExecuteDeleteAsync(token);
    }

    /// <summary>
    /// Deletes what must go before the planned lines can: the record rules that lead to them, and of the
    /// records that pay them the explanation, so those are as they started again: money out not explained,
    /// money in the pool's income (D67).
    /// </summary>
    internal static async Task DeleteLinksToLinesAsync(AllotmentDbContext context, IQueryable<PlannedLine> lines, CancellationToken token)
    {
        await context.RecordRules.Where(rule => lines.Any(line => line.Id == rule.PlannedLineId)).ExecuteDeleteAsync(token);
        await context.Records
            .Where(record => lines.Any(line => line.Id == record.PlannedLineId))
            .ExecuteUpdateAsync(change => change
                .SetProperty(record => record.Explanation, OpenRecords.StartsAs)
                .SetProperty(record => record.PlannedLineId, (int?)null), token);
    }
}