namespace Allotment.Core;

/// <summary>
/// What is known about a currency's rate for one user: the latest reference rate with its day, and the
/// user's own planning rate. Each rate is the units of the currency that one euro buys.
/// </summary>
/// <param name="Currency">The currency's code.</param>
/// <param name="Rate">The latest reference rate; null when none was ever fetched.</param>
/// <param name="Date">The day of <paramref name="Rate"/>.</param>
/// <param name="PlanningRate">The user's own rate, which their projection uses in place of the reference rate; null when none is set.</param>
public sealed record CurrencyRate(string Currency, decimal? Rate, DateOnly? Date, decimal? PlanningRate)
{
    /// <summary>
    /// The rate the user's sums use: the planning rate where one is set, and else the reference rate.
    /// </summary>
    public decimal? InUse => PlanningRate ?? Rate;

    /// <summary>
    /// The rate in use as a box starts with it: every decimal it has, and none of the noughts its column ends
    /// it with, "0.9" and not "0.90000000". A decimal divided by one keeps its value and drops them.
    /// </summary>
    public decimal? InUseTrimmed => InUse is { } rate ? rate / 1.0000000000000000000000000000m : null;
}