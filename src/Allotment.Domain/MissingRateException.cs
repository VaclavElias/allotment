namespace Allotment.Domain;

/// <summary>
/// A sum needed the rate of a currency that has none.
/// </summary>
public sealed class MissingRateException(string currency)
    : InvalidOperationException($"There is no exchange rate for {currency}. Fetch the rates or set a planning rate for it.")
{
    public string Currency { get; } = currency;
}