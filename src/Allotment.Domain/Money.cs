using System.Globalization;

namespace Allotment.Domain;

/// <summary>
/// An amount with the currency it is in, as its ISO 4217 code. An amount keeps its own currency and is
/// converted only where a sum needs it.
/// </summary>
public readonly record struct Money(decimal Amount, string Currency)
{
    /// <summary>
    /// The amount alone with the currency's decimals, as in "1,234.50", for a table that names its currency once.
    /// </summary>
    public string AmountText => Amount.ToString($"N{Currencies.DecimalsOf(Currency)}", CultureInfo.InvariantCulture);

    /// <summary>
    /// The amount with the currency's decimals and its code, as in "1,234.50 GBP".
    /// </summary>
    public override string ToString() => $"{AmountText} {Currency}";
}