namespace Allotment.Domain.Records;

/// <summary>
/// Adds the records up by what each was said to be: the real side of the plan, which the Flow tab draws.
/// </summary>
public static class Recorded
{
    /// <summary>
    /// What the records say month by month, the earliest month first, with no month that has no record. Each
    /// record comes with its account, for the currency, with its line and the line's shares where it pays one,
    /// and with its own shares where it is given to plots; one whose line or plots are not with it counts as
    /// not explained. An amount of an account in another currency is converted on its own, and only then
    /// divided between the plots, so the parts add up to it. A currency with no rate throws
    /// <see cref="MissingRateException"/>.
    /// </summary>
    public static IReadOnlyList<RecordedMonth> ByMonth(IEnumerable<Record> records, string currency, ExchangeRates rates)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(rates);

        return [.. records.GroupBy(record => Month.Of(record.Date)).OrderBy(month => month.Key).Select(month => new RecordedMonth(month.Key, SumsOf(month, currency, rates)))];
    }

    /// <summary>
    /// What the records say went out of one plot month by month, the earliest month first, with no month in
    /// which no record touches the plot: its part of what paid each commitment, and its part of what was
    /// given to plots with no commitment. The records come as <see cref="ByMonth"/> takes them, and a part
    /// is worked out as there: the amount is converted, then divided between all the plots of the line or of
    /// the record.
    /// </summary>
    public static IReadOnlyList<RecordedPlotMonth> OfPlot(IEnumerable<Record> records, int plotId, string currency, ExchangeRates rates)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(rates);

        var months = new SortedDictionary<Month, (SortedDictionary<int, decimal> Lines, decimal Other)>();

        foreach (var record in records)
        {
            var wentOut = -rates.Convert(record.Amount, record.Account?.Currency ?? currency, currency);
            var line = record.Explanation == RecordExplanation.Line ? record.Line : null;

            if (line is null && record.Explanation != RecordExplanation.Plots) continue;

            var shares = line is null ? record.Shares.Select(share => (share.PlotId, share.Parts)) : line.Shares.Select(share => (share.PlotId, share.Parts));

            if (PartOf(wentOut, [.. shares], plotId, currency) is not { } part) continue;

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

        return [.. months.Select(month => new RecordedPlotMonth(month.Key, AmountsOf(month.Value.Lines), month.Value.Other))];
    }

    private static RecordedSums SumsOf(IEnumerable<Record> records, string currency, ExchangeRates rates)
    {
        var incomes = new SortedDictionary<int, decimal>();
        var plots = new SortedDictionary<int, decimal>();
        decimal otherIncome = 0, noPlot = 0, unexplainedIn = 0, unexplainedOut = 0, transferredIn = 0, transferredOut = 0;
        int count = 0, unexplained = 0;

        foreach (var record in records)
        {
            var amount = rates.Convert(record.Amount, record.Account?.Currency ?? currency, currency);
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
                TakeOut(plots, -amount, [.. commitment.Shares.Select(share => (share.PlotId, share.Parts))], currency);
            }
            else if (record.Explanation == RecordExplanation.Plots && record.Shares.Count > 0)
            {
                TakeOut(plots, -amount, [.. record.Shares.Select(share => (share.PlotId, share.Parts))], currency);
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

    // What went out is divided between the plots by their parts, in the order of the plots' ids, as a
    // service divides a line and a record; money that came back is below zero and takes off what went out.
    private static void TakeOut(SortedDictionary<int, decimal> plots, decimal wentOut, List<(int PlotId, decimal Parts)> shares, string currency)
    {
        shares.Sort((one, other) => one.PlotId.CompareTo(other.PlotId));

        var amounts = Shares.Split(wentOut, [.. shares.Select(share => share.Parts)], currency);

        for (var index = 0; index < shares.Count; index++)
        {
            plots[shares[index].PlotId] = plots.GetValueOrDefault(shares[index].PlotId) + amounts[index];
        }
    }

    // One plot's part of what went out, divided as TakeOut divides it; null where the plot has no share.
    private static decimal? PartOf(decimal wentOut, List<(int PlotId, decimal Parts)> shares, int plotId, string currency)
    {
        shares.Sort((one, other) => one.PlotId.CompareTo(other.PlotId));

        var index = shares.FindIndex(share => share.PlotId == plotId);

        return index < 0 ? null : Shares.Split(wentOut, [.. shares.Select(share => share.Parts)], currency)[index];
    }

    private static List<RecordedAmount> AmountsOf(SortedDictionary<int, decimal> amounts) => [.. amounts.Select(amount => new RecordedAmount(amount.Key, amount.Value))];
}