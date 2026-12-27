namespace Allotment.Core;

/// <summary>
/// A pool's months ahead, as the plan says they go, in the pool's own currency unless <see cref="In"/> gave them
/// in another.
/// </summary>
/// <param name="Pool">The pool, with its plots in their order and what the user may do in it.</param>
/// <param name="Months">The months, the first one first; none when a rate is missing.</param>
/// <param name="Rates">The rates the sums were worked out with, and where they come from.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none; null when the months are there.</param>
public sealed record PoolProjection(PoolSummary Pool, IReadOnlyList<Monthly<ProjectedPool>> Months, RatesInUse Rates, string? MissingRate = null)
{
    /// <summary>
    /// The currency the months' amounts are in: the pool's own, or the one they were converted to.
    /// </summary>
    public string Currency { get; init; } = Pool.Currency;

    /// <summary>
    /// The amounts are not in the pool's own currency: they are to look at, each converted and rounded on
    /// its own, so a sum of them can differ from its parts added up.
    /// </summary>
    public bool IsConverted => Currency != Pool.Currency;

    /// <summary>
    /// The other pools the user has access to that these months depend on, in the user's order: an
    /// allotment's other end is one of them where the user sees it (<see cref="ProjectedPool.GivenTo"/>),
    /// and "another pool" where it is none.
    /// </summary>
    public IReadOnlyList<NamedPool> OtherPools { get; init; } = [];

    /// <summary>
    /// The same months in another currency, at the rates they were worked out with. A currency with no rate
    /// gives no months, and the result names it.
    /// </summary>
    public PoolProjection In(string currency)
    {
        if (currency == Currency) return this;

        try
        {
            return this with { Currency = currency, Months = [.. Months.Select(month => month with { Sums = month.Sums.In(Rates.Rates, Currency, currency) })] };
        }
        catch (MissingRateException missing)
        {
            return this with { Months = [], MissingRate = missing.Currency };
        }
    }
}