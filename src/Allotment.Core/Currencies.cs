using System.Collections.Frozen;

namespace Allotment.Core;

/// <summary>
/// The currencies Allotment offers: the euro and those the European Central Bank publishes a reference rate for,
/// each with the number of decimals an amount in it is rounded to.
/// </summary>
public static class Currencies
{
    public const string Euro = "EUR";

    private static readonly FrozenDictionary<string, int> _decimals = new Dictionary<string, int>
    {
        ["AUD"] = 2, ["BRL"] = 2, ["CAD"] = 2, ["CHF"] = 2, ["CNY"] = 2, ["CZK"] = 2, ["DKK"] = 2, [Euro] = 2,
        ["GBP"] = 2, ["HKD"] = 2, ["HUF"] = 2, ["IDR"] = 2, ["ILS"] = 2, ["INR"] = 2, ["ISK"] = 0, ["JPY"] = 0,
        ["KRW"] = 0, ["MXN"] = 2, ["MYR"] = 2, ["NOK"] = 2, ["NZD"] = 2, ["PHP"] = 2, ["PLN"] = 2, ["RON"] = 2,
        ["SEK"] = 2, ["SGD"] = 2, ["THB"] = 2, ["TRY"] = 2, ["USD"] = 2, ["ZAR"] = 2
    }.ToFrozenDictionary();

    /// <summary>
    /// The codes, in the order of the alphabet.
    /// </summary>
    public static IReadOnlyList<string> Codes { get; } = [.. _decimals.Keys.Order(StringComparer.Ordinal)];

    public static bool IsKnown(string? code) => code is not null && _decimals.ContainsKey(code);

    /// <summary>
    /// The sentence that refuses a currency Allotment does not offer, or null for one it does.
    /// </summary>
    public static string? Refusal(string? code) => IsKnown(code) ? null : $"'{code}' is not a currency Allotment offers. Use one of Currencies.Codes.";

    /// <summary>
    /// How many decimals an amount in the currency has: 2 for most, 0 for the yen.
    /// </summary>
    public static int DecimalsOf(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return _decimals.TryGetValue(code, out var decimals)
            ? decimals
            : throw new ArgumentException($"'{code}' is not a currency Allotment offers. Use one of Currencies.Codes.", nameof(code));
    }

    /// <summary>
    /// The amount rounded to the currency's decimals, a half away from zero.
    /// </summary>
    public static decimal Round(decimal amount, string code) => Math.Round(amount, DecimalsOf(code), MidpointRounding.AwayFromZero);
}