namespace Allotment.Services;

/// <summary>
/// A pool on the overview, with the sums of the overview's first month.
/// </summary>
/// <param name="Pool">The pool, with its plots and what the user may do in it.</param>
/// <param name="Own">The month in the pool's own currency; null when its plan starts later, or when a rate is missing.</param>
/// <param name="InSummary">The same in the summary currency, which the total adds up; null where <paramref name="Own"/> is.</param>
public sealed record OverviewPool(Pool Pool, OverviewSums? Own, OverviewSums? InSummary)
{
    /// <summary>
    /// The pool's own months from the overview's first, in the pool's currency, which the small line on its
    /// card draws: only those its plan has started by, and none when a rate is missing.
    /// </summary>
    public IReadOnlyList<OverviewMonth> Months { get; init; } = [];
}