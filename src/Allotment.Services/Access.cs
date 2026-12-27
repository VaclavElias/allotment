namespace Allotment.Services;

/// <summary>
/// Who may see and who may change what, in one place: a plot, a planned line, a rule, a bank account and a
/// record are seen and changed through their pool, and who sees and who changes a pool is said once, in
/// <see cref="PoolAccess"/>, which every rule here asks. Every query of a service starts from one of these,
/// so none reaches a row the signed-in user has no access to. A pool's place among the user's pools is read
/// here too, and nowhere else.
/// </summary>
internal static class Access
{
    /// <summary>
    /// The pools the user owns or is a member of.
    /// </summary>
    internal static IQueryable<Pool> VisibleTo(this IQueryable<Pool> pools, int userId) =>
        pools.Allowed(pool => pool.IsSeenBy(userId));

    /// <summary>
    /// The pools the user owns or is an editor of.
    /// </summary>
    internal static IQueryable<Pool> EditableBy(this IQueryable<Pool> pools, int userId) =>
        pools.Allowed(pool => pool.IsChangedBy(userId));

    /// <summary>
    /// The pools the user owns: what only an owner does, a rename, an invitation or a delete, starts here.
    /// </summary>
    internal static IQueryable<Pool> OwnedBy(this IQueryable<Pool> pools, int userId) =>
        pools.Where(pool => pool.OwnerId == userId);

    /// <summary>
    /// Loads with each pool the user's own membership, which <see cref="SetRoles(IEnumerable{Pool}, int)"/> reads.
    /// </summary>
    internal static IQueryable<Pool> WithMembershipOf(this IQueryable<Pool> pools, int userId) =>
        pools.Include(pool => pool.Members.Where(member => member.UserId == userId));

    /// <summary>
    /// The plots of the pools the user owns or is a member of.
    /// </summary>
    internal static IQueryable<Plot> VisibleTo(this IQueryable<Plot> plots, int userId) =>
        plots.Allowed(plot => plot.Pool!.IsSeenBy(userId));

    /// <summary>
    /// The plots of the pools the user owns or is an editor of.
    /// </summary>
    internal static IQueryable<Plot> EditableBy(this IQueryable<Plot> plots, int userId) =>
        plots.Allowed(plot => plot.Pool!.IsChangedBy(userId));

    /// <summary>
    /// The planned lines of the pools the user has access to, and the commitments of other pools that have a
    /// share in a plot of one: of such a line the user sees that share and no other.
    /// </summary>
    internal static IQueryable<PlannedLine> VisibleTo(this IQueryable<PlannedLine> lines, int userId) =>
        lines.Allowed(line => line.Pool!.IsSeenBy(userId) || line.Shares.Any(share => share.Plot!.Pool!.IsSeenBy(userId)));

    /// <summary>
    /// The planned lines of the pools the user owns or is an editor of. A share in a plot of the user's gives
    /// no right to change the line.
    /// </summary>
    internal static IQueryable<PlannedLine> EditableBy(this IQueryable<PlannedLine> lines, int userId) =>
        lines.Allowed(line => line.Pool!.IsChangedBy(userId));

    /// <summary>
    /// Loads a line's shares as the user sees them: those in plots of pools the user has access to.
    /// </summary>
    internal static IQueryable<PlannedLine> WithSharesFor(this IQueryable<PlannedLine> lines, int userId) =>
        lines.Include(PoolAccess.Written((PlannedLine line) => line.Shares.Where(share => share.Plot!.Pool!.IsSeenBy(userId))));

    /// <summary>
    /// The rules that take from a pool the user has access to or give to a plot of one.
    /// </summary>
    internal static IQueryable<AllotmentRule> VisibleTo(this IQueryable<AllotmentRule> rules, int userId) =>
        rules.Allowed(rule => rule.Pool!.IsSeenBy(userId) || rule.Plot!.Pool!.IsSeenBy(userId));

    /// <summary>
    /// The rules that take from a pool the user owns or is an editor of: a rule is changed where its money comes from.
    /// </summary>
    internal static IQueryable<AllotmentRule> EditableBy(this IQueryable<AllotmentRule> rules, int userId) =>
        rules.Allowed(rule => rule.Pool!.IsChangedBy(userId));

    /// <summary>
    /// The bank accounts of the pools the user owns or is a member of.
    /// </summary>
    internal static IQueryable<BankAccount> VisibleTo(this IQueryable<BankAccount> accounts, int userId) =>
        accounts.Allowed(account => account.Pool!.IsSeenBy(userId));

    /// <summary>
    /// The bank accounts of the pools the user owns or is an editor of.
    /// </summary>
    internal static IQueryable<BankAccount> EditableBy(this IQueryable<BankAccount> accounts, int userId) =>
        accounts.Allowed(account => account.Pool!.IsChangedBy(userId));

    /// <summary>
    /// The records of the bank accounts of the pools the user owns or is a member of. A share in a plot of
    /// the user's does not show a record of another pool's account.
    /// </summary>
    internal static IQueryable<Record> VisibleTo(this IQueryable<Record> records, int userId) =>
        records.Allowed(record => record.BankAccount!.Pool!.IsSeenBy(userId));

    /// <summary>
    /// The records of the bank accounts of the pools the user owns or is an editor of.
    /// </summary>
    internal static IQueryable<Record> EditableBy(this IQueryable<Record> records, int userId) =>
        records.Allowed(record => record.BankAccount!.Pool!.IsChangedBy(userId));

    /// <summary>
    /// The record rules of the pools the user owns or is a member of.
    /// </summary>
    internal static IQueryable<RecordRule> VisibleTo(this IQueryable<RecordRule> rules, int userId) =>
        rules.Allowed(rule => rule.Pool!.IsSeenBy(userId));

    /// <summary>
    /// The record rules of the pools the user owns or is an editor of.
    /// </summary>
    internal static IQueryable<RecordRule> EditableBy(this IQueryable<RecordRule> rules, int userId) =>
        rules.Allowed(rule => rule.Pool!.IsChangedBy(userId));

    /// <summary>
    /// The imports of statements into the bank accounts of the pools the user owns or is a member of.
    /// </summary>
    internal static IQueryable<StatementImport> VisibleTo(this IQueryable<StatementImport> imports, int userId) =>
        imports.Allowed(import => import.BankAccount!.Pool!.IsSeenBy(userId));

    /// <summary>
    /// The imports of statements into the bank accounts of the pools the user owns or is an editor of.
    /// </summary>
    internal static IQueryable<StatementImport> EditableBy(this IQueryable<StatementImport> imports, int userId) =>
        imports.Allowed(import => import.BankAccount!.Pool!.IsChangedBy(userId));

    /// <summary>
    /// Says on each pool what the user may do in it. The pools must have been loaded with the user's own membership.
    /// </summary>
    internal static void SetRoles(IEnumerable<Pool> pools, int userId)
    {
        foreach (var pool in pools)
        {
            pool.Role = pool.OwnerId == userId
                ? PoolRole.Owner
                : pool.Members.Find(member => member.UserId == userId)?.Role ?? PoolRole.Viewer;
        }
    }

    /// <summary>
    /// The pool's place among the user's pools: the owner's own, or the member's.
    /// </summary>
    internal static int PositionFor(Pool pool, int userId) =>
        pool.OwnerId == userId ? pool.Position : pool.Members.Find(member => member.UserId == userId)?.Position ?? 0;

    /// <summary>
    /// The pools in the user's order. A shared pool's place is the member's own, so the order is made here
    /// and not by the database; the pools must have been loaded with the user's own membership.
    /// </summary>
    internal static List<Pool> InTheUsersOrder(IEnumerable<Pool> pools, int userId) =>
        [.. pools.OrderBy(pool => PositionFor(pool, userId)).ThenBy(pool => pool.Id)];

    /// <summary>
    /// The place after the last of the user's pools, the user's own and those shared with the user alike,
    /// for a pool that is new to the user.
    /// </summary>
    internal static async Task<int> NextPositionAsync(AllotmentDbContext context, int userId, CancellationToken token)
    {
        var lastOwn = await context.Pools
            .OwnedBy(userId)
            .MaxAsync(pool => (int?)pool.Position, token) ?? 0;

        var lastShared = await context.PoolMembers
            .Where(member => member.UserId == userId)
            .MaxAsync(member => (int?)member.Position, token) ?? 0;

        return Math.Max(lastOwn, lastShared) + 1;
    }
}