namespace Allotment.Domain;

/// <summary>
/// A user's own rate for a currency, the units of it that one euro buys, which their projection uses in place
/// of the latest reference rate.
/// </summary>
public class PlanningRate
{
    public int UserId { get; set; }

    public User? User { get; set; }

    public required string Currency { get; set; }

    public decimal Rate { get; set; }
}