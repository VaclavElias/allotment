namespace Allotment.Domain;

/// <summary>
/// Divides an amount by parts, so that the shares add up to the whole exactly.
/// </summary>
public static class Shares
{
    /// <summary>
    /// The share of each part, in the order of the parts: each rounded to the currency's decimals, the last
    /// taking what the rounding left. Parts of 2 and 1 give two thirds and one third.
    /// </summary>
    public static decimal[] Split(decimal amount, IReadOnlyList<decimal> parts, string currency)
    {
        ArgumentNullException.ThrowIfNull(parts);

        if (parts.Count == 0)
        {
            throw new ArgumentException("An amount is divided between at least one part.", nameof(parts));
        }

        if (parts.Any(part => part <= 0))
        {
            throw new ArgumentException("Every part is more than zero.", nameof(parts));
        }

        var whole = parts.Sum();
        var shares = new decimal[parts.Count];
        var given = 0m;

        for (var index = 0; index < parts.Count - 1; index++)
        {
            shares[index] = Currencies.Round(amount * parts[index] / whole, currency);
            given += shares[index];
        }

        shares[^1] = amount - given;

        return shares;
    }

    /// <summary>
    /// One step of an amount that is put by in equal steps: the steps add up to the amount exactly, which the
    /// amount divided and rounded would not.
    /// </summary>
    public static decimal Step(decimal amount, int step, int steps, string currency)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(step, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(step, steps);

        return Currencies.Round(amount * step / steps, currency) - Currencies.Round(amount * (step - 1) / steps, currency);
    }
}