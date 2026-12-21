namespace Allotment.Domain.Planning;

/// <summary>
/// A planned line as the projection sees it: an income into its pool, or a commitment that goes out of the
/// plots of its shares.
/// </summary>
public sealed record PlanLine(int Id, int PoolId, PlannedLineKind Kind, Money Amount, Schedule Schedule)
{
    /// <summary>
    /// A commitment's shares, all of them, also those of plots the plan does not hold: the parts of every
    /// share decide what each one is. An income has none.
    /// </summary>
    public IReadOnlyList<PlanShare> Shares { get; init; } = [];
}