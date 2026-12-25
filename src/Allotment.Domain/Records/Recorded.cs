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

    private static List<RecordedAmount> AmountsOf(SortedDictionary<int, decimal> amounts) => [.. amounts.Select(amount => new RecordedAmount(amount.Key, amount.Value))];
}