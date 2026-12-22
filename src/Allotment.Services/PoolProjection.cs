namespace Allotment.Services;

/// <summary>
/// A pool's months ahead, as the plan says they go.
/// </summary>
/// <param name="Pool">The pool, with its plots in their order and what the user may do in it.</param>
/// <param name="Months">The months, the first one first; none when a rate is missing.</param>
/// <param name="Rates">The rates the sums were worked out with, and where they come from.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none; null when the months are there.</param>
public sealed record PoolProjection(Pool Pool, IReadOnlyList<PoolMonth> Months, RatesInUse Rates, string? MissingRate = null);