namespace Allotment.Core;

/// <summary>
/// Divides an amount between plots by their parts, in this one place: for the plan, for the records and for
/// what a page says of either (D61). The plots are taken in the order of their ids, whatever order they come
/// in, the parts add up to the amount exactly, and none of them has the other sign than the amount.
/// </summary>
public static class Shares
{
    /// <summary>
    /// What each plot takes of an amount, in the amount's own currency. Each part is rounded to the
    /// currency's decimals and is never more than what is left, and the last takes the rest: parts of 2 and
    /// 1 give two thirds and one third, and three cents between five plots are a cent for each of the first
    /// three.
    /// </summary>
    public static IReadOnlyList<ById<decimal>> Split(decimal amount, string currency, IReadOnlyDictionary<int, decimal> partsByPlot)
    {
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(partsByPlot);

        if (partsByPlot.Count == 0)
        {
            throw new ArgumentException("An amount is divided between at least one plot.", nameof(partsByPlot));
        }

        if (partsByPlot.Values.Any(parts => parts <= 0))
        {
            throw new ArgumentException("The parts of every plot are more than zero.", nameof(partsByPlot));
        }

        var inOrder = partsByPlot.OrderBy(plot => plot.Key).ToList();
        var whole = inOrder.Sum(plot => plot.Value);
        var divided = new List<ById<decimal>>(inOrder.Count);
        var left = amount;

        foreach (var (plotId, parts) in inOrder.Take(inOrder.Count - 1))
        {
            var part = Currencies.Round(amount * parts / whole, currency);

            // A part that was rounded up past what is left would leave the plots after it the other sign.
            if (Math.Abs(part) > Math.Abs(left))
            {
                part = left;
            }

            divided.Add(new ById<decimal>(plotId, part));
            left -= part;
        }

        divided.Add(new ById<decimal>(inOrder[^1].Key, left));

        return divided;
    }

    /// <summary>
    /// What each plot takes of an amount, each in the currency of its own pool: the one figure the plan and
    /// the records say of a plot. The amount is divided in its own currency first, between all the plots.
    /// The plots of that currency keep their parts. The parts of the plots of another currency are added
    /// up, converted together and divided again between those plots, so they add up to what was converted:
    /// where every plot is in one currency, that is the whole amount converted and then divided. A currency
    /// with no rate throws <see cref="MissingRateException"/>.
    /// </summary>
    public static IReadOnlyList<ById<Money>> Split(Money amount, IReadOnlyCollection<PlotShare> shares, ExchangeRates rates)
    {
        ArgumentNullException.ThrowIfNull(shares);
        ArgumentNullException.ThrowIfNull(rates);

        if (shares.DistinctBy(share => share.PlotId).Count() != shares.Count)
        {
            throw new ArgumentException("A plot takes one part of an amount: every share is of another plot.", nameof(shares));
        }

        var divided = Split(amount.Amount, amount.Currency, shares.ToDictionary(share => share.PlotId, share => share.Parts));
        var parts = new List<ById<Money>>(shares.Count);

        foreach (var plots in shares.GroupBy(share => share.Currency))
        {
            var currency = plots.Key;
            var theirs = divided.Where(part => plots.Any(share => share.PlotId == part.Id)).ToList();

            if (currency != amount.Currency)
            {
                var together = rates.Convert(theirs.Sum(part => part.Amount), amount.Currency, currency);
                theirs = [.. Split(together, currency, plots.ToDictionary(share => share.PlotId, share => share.Parts))];
            }

            parts.AddRange(theirs.Select(part => new ById<Money>(part.Id, new Money(part.Amount, currency))));
        }

        return [.. parts.OrderBy(part => part.Id)];
    }

    /// <summary>
    /// What each plot takes of an amount as a sum in one currency says it, where the parts add up to the
    /// amount converted to that currency. A plot of that currency has its own figure, the one
    /// <see cref="Split(Money, IReadOnlyCollection{PlotShare}, ExchangeRates)"/> gives it. The plots of
    /// another currency share the rest by their parts: what they take is theirs in their own currency, and
    /// here it is said so that the sums of a pool add up to its records.
    /// </summary>
    public static IReadOnlyList<ById<decimal>> SplitIn(string currency, Money amount, IReadOnlyCollection<PlotShare> shares, ExchangeRates rates)
    {
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(shares);

        var parts = Split(amount, shares, rates)
            .Where(part => part.Amount.Currency == currency)
            .Select(part => new ById<decimal>(part.Id, part.Amount.Amount))
            .ToList();

        var others = shares.Where(share => share.Currency != currency).ToDictionary(share => share.PlotId, share => share.Parts);

        if (others.Count > 0)
        {
            var rest = rates.Convert(amount.Amount, amount.Currency, currency) - parts.Sum(part => part.Amount);
            parts.AddRange(Split(rest, currency, others));
        }

        return [.. parts.OrderBy(part => part.Id)];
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