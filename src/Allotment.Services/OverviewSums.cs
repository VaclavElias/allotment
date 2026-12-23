using Allotment.Domain.Planning;

namespace Allotment.Services;

/// <summary>
/// One month of a pool, or of several added up, in one currency: what moved in the month and what is held at
/// its end.
/// </summary>
/// <param name="Income">What came in during the month.</param>
/// <param name="Allotted">What the allotments took out of what was not allotted.</param>
/// <param name="Spent">What the commitments took out of the plots.</param>
/// <param name="Remainder">What is not allotted to any plot at the month's end; below zero when the plan allots more than comes in.</param>
/// <param name="InPlots">What the plots hold at the month's end.</param>
public sealed record OverviewSums(decimal Income, decimal Allotted, decimal Spent, decimal Remainder, decimal InPlots)
{
    /// <summary>
    /// Nothing: what a sum starts from.
    /// </summary>
    public static OverviewSums None { get; } = new(0, 0, 0, 0, 0);

    /// <summary>
    /// A pool's month, in the pool's own currency.
    /// </summary>
    public static OverviewSums Of(ProjectedPool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);

        return new OverviewSums(pool.Income, pool.Allotted, pool.Plots.Sum(plot => plot.Spent), pool.Remainder, pool.Plots.Sum(plot => plot.Balance));
    }

    public static OverviewSums operator +(OverviewSums one, OverviewSums other)
    {
        ArgumentNullException.ThrowIfNull(one);
        ArgumentNullException.ThrowIfNull(other);

        return new OverviewSums(one.Income + other.Income, one.Allotted + other.Allotted, one.Spent + other.Spent, one.Remainder + other.Remainder, one.InPlots + other.InPlots);
    }

    /// <summary>
    /// The same sums in another currency, each rounded to that currency's decimals.
    /// </summary>
    public OverviewSums In(ExchangeRates rates, string from, string to)
    {
        ArgumentNullException.ThrowIfNull(rates);

        if (from == to) return this;

        return new OverviewSums(rates.Convert(Income, from, to), rates.Convert(Allotted, from, to), rates.Convert(Spent, from, to), rates.Convert(Remainder, from, to), rates.Convert(InPlots, from, to));
    }
}