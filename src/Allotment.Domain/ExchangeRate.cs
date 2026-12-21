namespace Allotment.Domain;

/// <summary>
/// The reference rate of a currency on a day, the same for everybody: the units of it that one euro buys.
/// </summary>
public class ExchangeRate
{
    public DateOnly Date { get; set; }

    public required string Currency { get; set; }

    public decimal Rate { get; set; }
}