using System.Linq.Expressions;

namespace Allotment.Services;

/// <summary>
/// Who sees a pool and who changes what is in it, said once (Q34): a pool is its owner's, and its members'
/// by their role. A rule of <see cref="Access"/> names the pool it goes by and asks <see cref="IsSeenBy"/>
/// or <see cref="IsChangedBy"/> of it. Neither is ever run: <see cref="Written"/> puts what it stands for in
/// its place before the database is asked, so the query is the same as if every rule said it in full, and
/// the day a role is added, or the owner becomes a member like any other, it is written here alone.
/// </summary>
internal static class PoolAccess
{
    private static readonly Expression<Func<Pool, int, bool>> _isSeenBy =
        (pool, userId) => pool.OwnerId == userId || pool.Members.Any(member => member.UserId == userId);

    private static readonly Expression<Func<Pool, int, bool>> _isChangedBy =
        (pool, userId) => pool.OwnerId == userId || pool.Members.Any(member => member.UserId == userId && member.Role == PoolRole.Editor);

    private static readonly Func<Pool, int, bool> _sees = _isSeenBy.Compile();

    /// <summary>
    /// In a rule: the user owns the pool or is a member of it.
    /// </summary>
    internal static bool IsSeenBy(this Pool pool, int userId) => throw OnlyInARule(nameof(IsSeenBy));

    /// <summary>
    /// In a rule: the user owns the pool or is an editor of it.
    /// </summary>
    internal static bool IsChangedBy(this Pool pool, int userId) => throw OnlyInARule(nameof(IsChangedBy));

    /// <summary>
    /// Whether the user owns a pool in memory or is a member of it: the rule <see cref="IsSeenBy"/> stands
    /// for, asked of a pool that was loaded with the user's own membership (<see cref="Access.WithMembershipOf"/>).
    /// <see cref="LoadedPlan"/> asks it, which reads pools whoever they are shared with.
    /// </summary>
    internal static bool Sees(Pool pool, int userId) => _sees(pool, userId);

    /// <summary>
    /// The rows a rule lets through, with what it asks of a pool written out.
    /// </summary>
    internal static IQueryable<T> Allowed<T>(this IQueryable<T> rows, Expression<Func<T, bool>> rule) => rows.Where(Written(rule));

    /// <summary>
    /// A rule with what it asks of a pool written out, for a query to take: a filter, or what an include loads.
    /// </summary>
    internal static Expression<Func<T, TResult>> Written<T, TResult>(Expression<Func<T, TResult>> rule) =>
        (Expression<Func<T, TResult>>)new Writer().Visit(rule);

    private static InvalidOperationException OnlyInARule(string name) =>
        new($"{name} stands in a rule of Access, which PoolAccess.Written writes out for the database. Of a pool in memory, ask PoolAccess.Sees, and Summaries.RoleIn for the role.");

    // Puts, where a rule asks IsSeenBy or IsChangedBy of a pool, what that says of a pool, with the rule's own
    // pool and user in the place of the two it is written with.
    private sealed class Writer : ExpressionVisitor
    {
        private readonly Dictionary<ParameterExpression, Expression> _named = [];

        internal Writer()
        {
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            var said = node.Method.DeclaringType != typeof(PoolAccess) ? null : node.Method.Name switch
            {
                nameof(IsSeenBy) => _isSeenBy,
                nameof(IsChangedBy) => _isChangedBy,
                _ => null
            };

            if (said is null) return base.VisitMethodCall(node);

            _named[said.Parameters[0]] = Visit(node.Arguments[0]);
            _named[said.Parameters[1]] = Visit(node.Arguments[1]);

            return Visit(said.Body);
        }

        protected override Expression VisitParameter(ParameterExpression node) => _named.GetValueOrDefault(node, node);
    }
}