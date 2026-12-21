namespace Allotment.Infrastructure.Rates;

/// <summary>
/// The reference rates of one day as a source gave them: for each currency, the units of it that one euro buys.
/// </summary>
public sealed record DailyRates(DateOnly Date, IReadOnlyDictionary<string, decimal> PerEuro);