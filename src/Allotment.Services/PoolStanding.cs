namespace Allotment.Services;

/// <summary>
/// What the plan says a pool holds at the start of a month, in the pool's currency.
/// </summary>
/// <param name="Month">The month.</param>
/// <param name="Remainder">What is not allotted to any plot.</param>
/// <param name="Balances">What each plot that has started by then holds, by the plot's id.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none, so the amounts are what the plan opens with; null otherwise.</param>
public sealed record PoolStanding(Month Month, decimal Remainder, IReadOnlyDictionary<int, decimal> Balances, string? MissingRate = null);