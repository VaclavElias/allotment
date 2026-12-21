namespace Allotment.Services;

/// <summary>
/// Deletes what users own, for an account and for an old demo alike. Pools do not go with their owner in the
/// database, and a share and a rule do not go with their plot, so they are deleted here, in the order the
/// foreign keys ask for. The caller holds the transaction.
/// </summary>
internal static class UserData
{
    /// <summary>
    /// Deletes the users' pools with everything in them, and their planning rates. The users stay, with their settings.
    /// </summary>
    internal static async Task DeleteAsync(AllotmentDbContext context, IReadOnlyCollection<int> userIds, CancellationToken token)
    {
        await DeleteLinksToPlotsAsync(context, context.Plots.Where(plot => userIds.Contains(plot.Pool!.OwnerId)), token);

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
    /// Deletes what must go before the plots can: the rules that give to them and the shares that go out of
    /// them, of other pools' lines too, and with a share the commitment it was the last share of.
    /// </summary>
    internal static async Task DeleteLinksToPlotsAsync(AllotmentDbContext context, IQueryable<Plot> plots, CancellationToken token)
    {
        var plotIds = plots.Select(plot => plot.Id);
        var lineIds = await context.PlannedLineShares.Where(share => plotIds.Contains(share.PlotId)).Select(share => share.PlannedLineId).Distinct().ToListAsync(token);

        await context.AllotmentRules.Where(rule => plotIds.Contains(rule.PlotId)).ExecuteDeleteAsync(token);
        await context.PlannedLineShares.Where(share => plotIds.Contains(share.PlotId)).ExecuteDeleteAsync(token);
        await context.PlannedLines.Where(line => lineIds.Contains(line.Id) && !line.Shares.Any()).ExecuteDeleteAsync(token);
    }
}