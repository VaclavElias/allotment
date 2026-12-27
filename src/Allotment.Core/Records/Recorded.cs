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
    /// What the records say month by month, the earliest month first, with no month that has no record. An
    /// amount of an account in another currency is converted on its own, and only then divided between the
    /// plots, so the parts add up to it. A currency with no rate throws <see cref="MissingRateException"/>.
    /// </summary>
    public static IReadOnlyList<Monthly<RecordedSums>> ByMonth(IEnumerable<CountedRecord> records, string currency, ExchangeRates rates)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(rates);

        return [.. records.GroupBy(record => Month.Of(record.Date)).OrderBy(month => month.Key).Select(month => new Monthly<RecordedSums>(month.Key, SumsOf(month, currency, rates)))];
    }

    /// <summary>
    /// What the records say went out of one plot month by month, the earliest month first, with no month in
    /// which no record touches the plot: its part of what paid each commitment, and its part of what was
    /// given to plots with no commitment. A part is worked out as <see cref="ByMonth"/> does: the amount is
    /// converted, then divided between all the plots of the line or of the record.
    /// </summary>
    public static IReadOnlyList<Monthly<RecordedPlotSums>> OfPlot(IEnumerable<CountedRecord> records, int plotId, string currency, ExchangeRates rates)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(rates);

        var months = new SortedDictionary<Month, (SortedDictionary<int, decimal> Lines, decimal Other)>();

        foreach (var record in records)
        {
            var wentOut = -rates.Convert(record.Amount.Amount, record.Amount.Currency, currency);
            var line = record.Explanation == RecordExplanation.Line ? record.Line : null;

            if (line is null && record.Explanation != RecordExplanation.Plots) continue;

            var parts = Divided(wentOut, line?.Shares ?? record.Shares, currency);

            if (!parts.Exists(share => share.Id == plotId)) continue;

            var part = parts.Of(plotId);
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

    private static RecordedSums SumsOf(IEnumerable<CountedRecord> records, string currency, ExchangeRates rates)
    {
        var incomes = new SortedDictionary<int, decimal>();
        var plots = new SortedDictionary<int, decimal>();
        decimal otherIncome = 0, noPlot = 0, unexplainedIn = 0, unexplainedOut = 0, transferredIn = 0, transferredOut = 0;
        int count = 0, unexplained = 0;

        foreach (var record in records)
        {
            var amount = rates.Convert(record.Amount.Amount, record.Amount.Currency, currency);
            count++;

            if (record.Explanation == RecordExplanation.Transfer)
            {
                transferredIn += Math.Max(amount, 0);
                transferredOut -= Math.Min(amount, 0);
            }
            else if (record.Explanation == RecordExplanation.Income)
            {
                otherIncome += amount;
            }
            else if (record.Explanation == RecordExplanation.Line && record.Line is { Kind: PlannedLineKind.Income } income)
            {
                incomes[income.Id] = incomes.GetValueOrDefault(income.Id) + amount;
            }
            else if (record.Explanation == RecordExplanation.Line && record.Line is { Shares.Count: 0 })
            {
                noPlot -= amount;
            }
            else if (record.Explanation == RecordExplanation.Line && record.Line is { } commitment)
            {
                TakeOut(plots, -amount, commitment.Shares, currency);
            }
            else if (record.Explanation == RecordExplanation.Plots && record.Shares.Count > 0)
            {
                TakeOut(plots, -amount, record.Shares, currency);
            }
            else
            {
                unexplained++;
                unexplainedIn += Math.Max(amount, 0);
                unexplainedOut -= Math.Min(amount, 0);
            }
        }

        return new RecordedSums(AmountsOf(incomes), otherIncome, AmountsOf(plots), noPlot, unexplainedIn, unexplainedOut, transferredIn, transferredOut, count, unexplained);
    }

    // Money that came back is below zero and takes off what went out.
    private static void TakeOut(SortedDictionary<int, decimal> plots, decimal wentOut, IReadOnlyList<PlotShare> shares, string currency)
    {
        foreach (var part in Divided(wentOut, shares, currency))
        {
            plots[part.Id] = plots.GetValueOrDefault(part.Id) + part.Amount;
        }
    }

    // What went out, divided between the plots by their parts, in the order of the plots' ids, as a service
    // divides a line and a record; nothing where there is no plot.
    private static List<ById<decimal>> Divided(decimal wentOut, IReadOnlyList<PlotShare> shares, string currency)
    {
        if (shares.Count == 0) return [];

        var inOrder = shares.OrderBy(share => share.PlotId).ToList();
        var amounts = Shares.Split(wentOut, [.. inOrder.Select(share => share.Parts)], currency);

        return [.. inOrder.Select((share, index) => new ById<decimal>(share.PlotId, amounts[index]))];
    }

    private static List<ById<decimal>> AmountsOf(SortedDictionary<int, decimal> amounts) => [.. amounts.Select(amount => new ById<decimal>(amount.Key, amount.Value))];
}