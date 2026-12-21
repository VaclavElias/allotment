namespace Allotment.Services;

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
}