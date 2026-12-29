namespace Allotment.Core;

/// <summary>
/// Adds the records up by what each was said to be: the real side of the plan, which the Flow tab draws. It
/// takes records of its own (<see cref="CountedRecord"/>), as <see cref="Projection"/> takes a
/// <see cref="Plan"/>: each says its currency and comes with its line or its plots, so no sum depends on what
/// a query happened to load.
/// </summary>
public static class Recorded
{
    /// <summary>
    /// What the records of a pool say month by month, the earliest month first, with no month that has no
    /// record. An amount of an account in another currency is converted on its own. What a record takes out
    /// of each plot adds up to that amount (<see cref="Shares.SplitIn"/>): a plot of the pool's currency has
    /// the figure the plan says of it too, and the plots of another currency share the rest. A currency with
    /// no rate throws <see cref="MissingRateException"/>.
    /// </summary>
    /// <param name="records">The records of the pool's accounts.</param>
    /// <param name="currency">The pool's currency, which a record is divided between its plots in.</param>
    /// <param name="rates">The rates the amounts are converted at.</param>
    /// <param name="shownIn">
    /// Another currency to say the sums in, to look at: a record's amount is converted to it, and each
    /// plot's part is converted on its own, as the plan's is (<see cref="ProjectedPool.In"/>), so the parts
    /// of a record can differ from its amount by the currency's smallest unit (D38).
    /// </param>
    public static IReadOnlyList<Monthly<RecordedSums>> ByMonth(IEnumerable<CountedRecord> records, string currency, ExchangeRates rates, string? shownIn = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(rates);

        var view = new View(currency, shownIn ?? currency, rates);

        return [.. records.GroupBy(record => Month.Of(record.Date)).OrderBy(month => month.Key).Select(month => new Monthly<RecordedSums>(month.Key, SumsOf(month, view)))];
    }

    /// <summary>
    /// What the records say went out of one plot month by month, the earliest month first, with no month in
    /// which no record touches the plot: its part of what paid each commitment, and its part of what was
    /// given to plots with no commitment. A part is worked out as <see cref="ByMonth"/> does, over all the
    /// plots of the line or of the record, and is one figure in the plot's own currency.
    /// </summary>
    public static IReadOnlyList<Monthly<RecordedPlotSums>> OfPlot(IEnumerable<CountedRecord> records, int plotId, string currency, ExchangeRates rates)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(rates);

        var months = new SortedDictionary<Month, (SortedDictionary<int, decimal> Lines, decimal Other)>();
        var view = new View(currency, currency, rates);

        foreach (var record in records)
        {
            var line = record.Explanation == RecordExplanation.Line ? record.Line : null;

            if (line is null && record.Explanation != RecordExplanation.Plots) continue;

            var shares = line?.Shares ?? record.Shares;

            if (!shares.Any(share => share.PlotId == plotId)) continue;

            var part = Divided(record, shares, view).Of(plotId);
            var month = Month.Of(record.Date);
            var (lines, other) = months.GetValueOrDefault(month, ([], 0));

            if (line is null)
            {
                other += part;
            }
            else
            {
                lines[line.Id] = lines.GetValueOrDefault(line.Id) + part;
            }

            months[month] = (lines, other);
        }

        return [.. months.Select(month => new Monthly<RecordedPlotSums>(month.Key, new RecordedPlotSums(AmountsOf(month.Value.Lines), month.Value.Other)))];
    }

    private static RecordedSums SumsOf(IEnumerable<CountedRecord> records, View view)
    {
        var incomes = new SortedDictionary<int, decimal>();
        var plots = new SortedDictionary<int, decimal>();
        var commitments = new SortedDictionary<int, decimal>();
        decimal otherIncome = 0, noPlot = 0, unexplainedIn = 0, unexplainedOut = 0, transferredIn = 0, transferredOut = 0;
        int count = 0, unexplained = 0;

        foreach (var record in records)
        {
            var amount = view.Rates.Convert(record.Amount.Amount, record.Amount.Currency, view.ShownIn);
            count++;

            if (record.Explanation == RecordExplanation.Transfer)
            {
                // Money between accounts is counted apart, each way: it neither came in nor went out.
                transferredIn += Math.Max(amount, 0);
                transferredOut -= Math.Min(amount, 0);
            }
            else if (record.Explanation == RecordExplanation.Income)
            {
                // Income that no planned line expected.
                otherIncome += amount;
            }
            else if (record.Explanation == RecordExplanation.Line && record.Line is { Kind: PlannedLineKind.Income } income)
            {
                // The payment of a planned income, under its line.
                incomes[income.Id] = incomes.GetValueOrDefault(income.Id) + amount;
            }
            else if (record.Explanation == RecordExplanation.Line && record.Line is { Shares.Count: 0 })
            {
                // A commitment that goes out of no plot.
                noPlot -= amount;
            }
            else if (record.Explanation == RecordExplanation.Line && record.Line is { } commitment)
            {
                // A commitment's payment, divided among its plots as the line says.
                var parts = Divided(record, commitment.Shares, view);

                TakeOut(plots, parts);
                commitments[commitment.Id] = commitments.GetValueOrDefault(commitment.Id) + parts.Sum(part => part.Amount);
            }
            else if (record.Explanation == RecordExplanation.Plots && record.Shares.Count > 0)
            {
                // What was given to plots, divided as the record says.
                TakeOut(plots, Divided(record, record.Shares, view));
            }
            else
            {
                // Nobody said what it is, or what it was given to is gone.
                unexplained++;
                unexplainedIn += Math.Max(amount, 0);
                unexplainedOut -= Math.Min(amount, 0);
            }
        }

        return new RecordedSums(AmountsOf(incomes), otherIncome, AmountsOf(plots), noPlot, unexplainedIn, unexplainedOut, transferredIn, transferredOut, count, unexplained) { Commitments = AmountsOf(commitments) };
    }

    // Money that came back is below zero and takes off what went out.
    private static void TakeOut(SortedDictionary<int, decimal> plots, IReadOnlyList<ById<decimal>> parts)
    {
        foreach (var part in parts)
        {
            plots[part.Id] = plots.GetValueOrDefault(part.Id) + part.Amount;
        }
    }

    // What the record took out of each of the plots, in the order of the plots' ids: the record's own
    // amount, divided in the pool's currency, and each part converted on its own where the sums are said in
    // another. Nothing where there is no plot.
    private static IReadOnlyList<ById<decimal>> Divided(CountedRecord record, IReadOnlyList<PlotShare> shares, View view)
    {
        if (shares.Count == 0) return [];

        var wentOut = new Money(-record.Amount.Amount, record.Amount.Currency);

        return [.. Shares.SplitIn(view.Currency, wentOut, shares, view.Rates).Select(part => part with { Amount = view.Rates.Convert(part.Amount, view.Currency, view.ShownIn) })];
    }

    private static List<ById<decimal>> AmountsOf(SortedDictionary<int, decimal> amounts) => [.. amounts.Select(amount => new ById<decimal>(amount.Key, amount.Value))];

    // The currency the records are divided in, which is the pool's or the plot's own, the one the sums are
    // said in, and the rates between them.
    private sealed record View(string Currency, string ShownIn, ExchangeRates Rates);
}