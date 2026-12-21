namespace Allotment.Services;

/// <summary>
/// The rates one user's sums are worked out with, and where they come from, so a total can say so.
/// </summary>
/// <param name="Rates">The rates, a planning rate in the place of the reference rate where the user set one.</param>
/// <param name="Day">The latest day of the reference rates among them; null when there is none.</param>
/// <param name="PlannedCurrencies">The currencies whose rate is the user's own, by code.</param>
public sealed record RatesInUse(ExchangeRates Rates, DateOnly? Day, IReadOnlyList<string> PlannedCurrencies);