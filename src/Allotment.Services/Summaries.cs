namespace Allotment.Services;

/// <summary>
/// Says the signed-in user's part of what a page is handed, in one place (D51, D66): what that user is in a
/// pool, which pools and plots that user sees, by their names, and which parts of a line or a record. A query
/// reads the rest itself, to what its page needs. A pool the user has no access to, and a plot of one, is
/// never read by its name here, so nothing of it can reach a page: of such a place a read model says
/// "elsewhere" and no more.
/// </summary>
internal static class Summaries
{
    /// <summary>
    /// What the user is in a pool: its owner, or what the user's membership says. The pool must have been
    /// loaded with the user's own membership (<see cref="Access.WithMembershipOf"/>); one that was not is
    /// handed as to a viewer, who changes nothing.
    /// </summary>
    internal static PoolRole RoleIn(Pool pool, int userId) =>
        pool.OwnerId == userId ? PoolRole.Owner : pool.Members.Find(member => member.UserId == userId)?.Role ?? PoolRole.Viewer;

    /// <summary>
    /// A pool as a page is handed it, with its plots where they were loaded, in the order they were loaded in.
    /// The pool is one the user has access to, loaded with the user's own membership.
    /// </summary>
    internal static PoolSummary Of(Pool pool, int userId)
    {
        var role = RoleIn(pool, userId);

        return new PoolSummary
        {
            Id = pool.Id,
            Name = pool.Name,
            Currency = pool.Currency,
            Colour = pool.Colour,
            StartsOn = pool.StartsOn,
            OpeningRemainder = pool.OpeningRemainder,
            Role = role,
            Plots = [.. pool.Plots.Select(plot => Of(plot, pool, role))]
        };
    }

    /// <summary>
    /// A plot as a page is handed it, with what it says of its pool and of the user's part in that pool.
    /// </summary>
    internal static PlotSummary Of(Plot plot, Pool pool, PoolRole role) => new()
    {
        Id = plot.Id,
        PoolId = plot.PoolId,
        Name = plot.Name,
        Colour = plot.Colour,
        StartsOn = plot.StartsOn,
        OpeningBalance = plot.OpeningBalance,
        Target = plot.Target,
        TargetMonth = plot.TargetMonth,
        PoolName = pool.Name,
        PoolColour = pool.Colour,
        Currency = pool.Currency,
        CanEdit = role >= PoolRole.Editor
    };

    /// <summary>
    /// A planned line as a page is handed it. The line comes with all its shares; its pool is given where the
    /// user has access to it, and the plots are those of its shares that the user sees. Of a line of a pool
    /// the user has no access to, the amount is what goes out of the plots the user sees (Q43).
    /// </summary>
    internal static LineSummary Of(PlannedLine line, NamedPool? pool, IReadOnlyDictionary<int, NamedPlot> seenPlots)
    {
        var parts = PartsOf(line.Amount, line.Currency, [.. line.Shares.Select(share => (share.PlotId, share.Parts))], seenPlots);

        return new LineSummary
        {
            Id = line.Id,
            Pool = pool,
            Kind = line.Kind,
            Name = line.Name,
            Amount = new Money(pool is null ? parts.Sum(part => part.Amount) : line.Amount, line.Currency),
            Schedule = new Schedule(line.StartsOn, line.IntervalMonths, line.EndsOn),
            Parts = parts,
            HasPartElsewhere = parts.Count < line.Shares.Count,
            Version = line.Version
        };
    }

    /// <summary>
    /// An allotment rule as a page is handed it: with its pool and its formula where the user has access to
    /// that pool, and with its plot and the plot's pool where the user sees the plot (Q43).
    /// </summary>
    internal static RuleSummary Of(AllotmentRule rule, IReadOnlyDictionary<int, NamedPool> seenPools, IReadOnlyDictionary<int, NamedPlot> seenPlots)
    {
        var from = seenPools.GetValueOrDefault(rule.PoolId);
        var plot = seenPlots.GetValueOrDefault(rule.PlotId);

        return new RuleSummary
        {
            Id = rule.Id,
            From = from,
            Plot = plot,
            To = plot is null ? null : seenPools.GetValueOrDefault(plot.PoolId),
            Formula = from is null ? null : new RuleFormula(
                rule.Kind,
                rule is { Amount: { } amount, Currency: { } currency } ? new Money(amount, currency) : null,
                rule.Percentage,
                rule.FromMonth,
                rule.UntilMonth)
        };
    }

    /// <summary>
    /// Those of the pools that the user has access to, by their ids, each as a row names it.
    /// </summary>
    internal static async Task<Dictionary<int, NamedPool>> SeenPoolsAsync(AllotmentDbContext context, int userId, IReadOnlyCollection<int> poolIds, CancellationToken token)
    {
        if (poolIds.Count == 0) return [];

        return await context.Pools.AsNoTracking()
            .VisibleTo(userId)
            .Where(pool => poolIds.Contains(pool.Id))
            .Select(pool => new NamedPool(pool.Id, pool.Name, pool.Currency, pool.Colour))
            .ToDictionaryAsync(pool => pool.Id, token);
    }

    /// <summary>
    /// Those of the plots that the user sees, by their ids, each as a row names it.
    /// </summary>
    internal static async Task<Dictionary<int, NamedPlot>> SeenPlotsAsync(AllotmentDbContext context, int userId, IReadOnlyCollection<int> plotIds, CancellationToken token)
    {
        if (plotIds.Count == 0) return [];

        return await context.Plots.AsNoTracking()
            .VisibleTo(userId)
            .Where(plot => plotIds.Contains(plot.Id))
            .Select(plot => new NamedPlot(plot.Id, plot.PoolId, plot.Name, plot.Pool!.Name, plot.Colour))
            .ToDictionaryAsync(plot => plot.Id, token);
    }

    /// <summary>
    /// The parts of a line or of a record as the user sees them. What each comes to is worked out over every
    /// part, in the order of the plots' ids, so that they add up to the amount, and only then are the parts
    /// of plots the user does not see left out.
    /// </summary>
    internal static List<PlotPart> PartsOf(decimal amount, string currency, IReadOnlyList<(int PlotId, decimal Parts)> shares, IReadOnlyDictionary<int, NamedPlot> seen)
    {
        if (shares.Count == 0) return [];

        var inOrder = shares.OrderBy(share => share.PlotId).ToList();
        var amounts = Shares.Split(amount, [.. inOrder.Select(share => share.Parts)], currency);

        return [.. inOrder
            .Select((share, index) => (share.PlotId, share.Parts, Amount: amounts[index]))
            .Where(part => seen.ContainsKey(part.PlotId))
            .Select(part => new PlotPart(seen[part.PlotId], part.Parts, part.Amount))];
    }
}