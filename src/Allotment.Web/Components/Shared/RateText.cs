using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Says the rates a sum across currencies was worked out with, each with where it comes from, as in
/// "1 EUR = 0.83609 GBP, the reference rate of 22 December 2026".
/// </summary>
internal static class RateText
{
    /// <summary>
    /// The rate of each of the currencies into the one the sum is in, the sum's own left out; nothing when
    /// there is no other currency or a rate is missing.
    /// </summary>
    internal static string Of(RatesInUse rates, IEnumerable<string> from, string to)
    {
        var parts = new List<string>();

        foreach (var currency in from.Where(currency => currency != to).Distinct().Order(StringComparer.Ordinal))
        {
            try
            {
                parts.Add($"1 {currency} = {rates.Rates.Rate(currency, to).ToString("0.#####", CultureInfo.InvariantCulture)} {to}, {SourceOf(rates, currency, to)}");
            }
            catch (MissingRateException)
            {
                return "";
            }
        }

        return string.Join("; ", parts);
    }

    // A rate between two currencies is the user's own when either of them has a planning rate.
    private static string SourceOf(RatesInUse rates, string from, string to)
    {
        if (rates.PlannedCurrencies.Contains(from) || rates.PlannedCurrencies.Contains(to)) return "your planning rate";

        return rates.Day is { } day ? $"the reference rate of {ScheduleText.Date(day)}" : "the reference rate";
    }
}