using Allotment.Domain.Planning;

namespace Allotment.Domain.Records;

/// <summary>
/// Sets the plan of a pool beside its records, month by month (D46): the records change nothing of the plan,
/// and the two are only shown together.
/// </summary>
public static class Compared
{
    /// <summary>
    /// Returns every month from one to another, each with what the plan said and what the records say, both
    /// in one currency. A month the plan has nothing of, as one before it starts, has nothing planned, and so
    /// has a plot that had not started; a month with no record has nothing recorded.
    /// </summary>
    /// <param name="first">The first month.</param>
    /// <param name="last">The last month.</param>
    /// <param name="plotIds">The pool's plots, in the order the months name them in.</param>
    /// <param name="planned">The pool as the plan has it, by month.</param>
    /// <param name="recorded">What the records of the pool's accounts say, by month.</param>
    public static IReadOnlyList<ComparedMonth> ByMonth(Month first, Month last, IReadOnlyList<int> plotIds, IReadOnlyDictionary<Month, ProjectedPool> planned, IEnumerable<RecordedMonth> recorded)
    {
        ArgumentNullException.ThrowIfNull(plotIds);
        ArgumentNullException.ThrowIfNull(planned);
        ArgumentNullException.ThrowIfNull(recorded);

        if (first > last)
        {
            throw new ArgumentException($"The months asked for run from {first} to {last}. The first month is the last one or one before it.", nameof(last));
        }

        var real = recorded.ToDictionary(month => month.Month, month => month.Sums);
        var months = new List<ComparedMonth>();

        for (var month = first; month <= last; month = month.AddMonths(1))
        {
            months.Add(new ComparedMonth(month, Of(plotIds, planned.GetValueOrDefault(month), real.GetValueOrDefault(month, RecordedSums.None))));
        }

        return months;
    }

    // What came back into a plot is taken off what went out of it, and is not counted as having come in.
    private static ComparedSums Of(IReadOnlyList<int> plotIds, ProjectedPool? planned, RecordedSums real)
    {
        var plots = plotIds
            .Select(plotId => new ComparedPlot(plotId, new ComparedAmount(
                planned?.Plots.FirstOrDefault(plot => plot.PlotId == plotId)?.Spent,
                real.Plots.FirstOrDefault(plot => plot.Id == plotId)?.Amount ?? 0)))
            .ToList();
        var elsewhere = real.Plots.Where(plot => !plotIds.Contains(plot.Id)).Sum(plot => plot.Amount) + real.NoPlot;

        // An income of its own: what the line said of the month, as often as it fell in it, and what the records
        // say. One that came in a month its line did not fall in has nothing planned there, and no plan at all
        // where the month has none.
        var plannedIncomes = planned?.Incomes.GroupBy(line => line.LineId).ToDictionary(line => line.Key, line => line.Sum(fell => fell.Amount)) ?? [];
        var realIncomes = real.Incomes.GroupBy(income => income.Id).ToDictionary(income => income.Key, income => income.Sum(part => part.Amount));
        var incomes = plannedIncomes.Keys.Union(realIncomes.Keys).Order()
            .Select(lineId => new ComparedIncome(lineId, new ComparedAmount(planned is null ? null : plannedIncomes.GetValueOrDefault(lineId), realIncomes.GetValueOrDefault(lineId))))
            .ToList();
        var otherIncome = real.OtherIncome + real.UnexplainedIn;
        var cameIn = incomes.Sum(income => income.Amount.Real) + otherIncome;
        var wentOut = plots.Sum(plot => plot.Amount.Real) + elsewhere + real.UnexplainedOut;

        return new ComparedSums(
            new ComparedAmount(planned?.Income, cameIn),
            incomes,
            otherIncome,
            plots,
            elsewhere,
            real.UnexplainedOut,
            new ComparedAmount(planned?.Plots.Sum(plot => plot.Spent), wentOut),
            real.Moved);
    }
}