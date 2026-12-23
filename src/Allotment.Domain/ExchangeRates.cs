namespace Allotment.Domain;

/// <summary>
/// The rates of one day, each the units of a currency that one euro buys, as the European Central Bank
/// publishes them. The euro needs no rate.
/// </summary>
public sealed class ExchangeRates
{
    private readonly Dictionary<string, decimal> _perEuro;

    public ExchangeRates(IReadOnlyDictionary<string, decimal> perEuro)
    {
        ArgumentNullException.ThrowIfNull(perEuro);

        foreach (var (currency, rate) in perEuro)
        {
            if (rate <= 0)
            {
                throw new ArgumentException($"The rate of {currency} is {rate}. A rate is more than zero.", nameof(perEuro));
            }
        }

        _perEuro = new Dictionary<string, decimal>(perEuro);
    }

    /// <summary>
    /// No rates: enough where every amount is in one currency.
    /// </summary>
    public static ExchangeRates None { get; } = new(new Dictionary<string, decimal>());

    /// <summary>
    /// The amount in the other currency, rounded to that currency's decimals. An amount that is in it already
    /// comes back as it is.
    /// </summary>
    public decimal Convert(decimal amount, string from, string to)
    {
        if (from == to) return amount;

        return Currencies.Round(amount * RateOf(to) / RateOf(from), to);
    }

    /// <summary>
    /// How much of the other currency one unit of a currency buys, not rounded: what a page shows beside a
    /// sum it converted.
    /// </summary>
    public decimal Rate(string from, string to) => from == to ? 1 : RateOf(to) / RateOf(from);

    private decimal RateOf(string currency)
    {
        if (currency == Currencies.Euro) return 1;

        return _perEuro.TryGetValue(currency, out var rate) ? rate : throw new MissingRateException(currency);
    }
}