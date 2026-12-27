namespace Allotment.Core;

/// <summary>
/// Every pool the user sees, added up in one currency: each pool's first month, which is the current one
/// unless another was asked for, and the months from it of all of them together.
/// </summary>
/// <param name="Currency">The summary currency, which the totals are in.</param>
/// <param name="Pools">The pools, in the user's order, each with the first month.</param>
/// <param name="Months">The months of all pools together, the first one first; none when a rate is missing.</param>
/// <param name="Rates">The rates the sums were worked out with, and where they come from.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none; null when the sums are there.</param>
public sealed record OverviewProjection(string Currency, IReadOnlyList<OverviewPool> Pools, IReadOnlyList<Monthly<OverviewSums>> Months, RatesInUse Rates, string? MissingRate = null);