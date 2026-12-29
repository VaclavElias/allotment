namespace Allotment.Core;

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
    public static IReadOnlyList<Monthly<ComparedSums>> ByMonth(Month first, Month last, IReadOnlyList<int> plotIds, IReadOnlyDictionary<Month, ProjectedPool> planned, IEnumerable<Monthly<RecordedSums>> recorded)
    {
        ArgumentNullException.ThrowIfNull(plotIds);
        ArgumentNullException.ThrowIfNull(planned);
        ArgumentNullException.ThrowIfNull(recorded);

        if (first > last)
        {
            throw new ArgumentException($"The months asked for run from {first} to {last}. The first month is the last one or one before it.", nameof(last));
        }

        var real = recorded.ToDictionary(month => month.Month, month => month.Sums);
        var months = new List<Monthly<ComparedSums>>();

        for (var month = first; month <= last; month = month.AddMonths(1))
        {
            months.Add(new Monthly<ComparedSums>(month, Of(plotIds, planned.GetValueOrDefault(month), real.GetValueOrDefault(month, RecordedSums.None))));
        }

        return months;
    }

    /// <summary>
    /// Returns every month from one to another of one plot, each with what its commitments said and what
    /// the records say went out of it, commitment by commitment, in its pool's currency. A month the plan
    /// has nothing of the plot, as one before it starts, has nothing planned.
    /// </summary>
    /// <param name="first">The first month.</param>
    /// <param name="last">The last month.</param>
    /// <param name="planned">The plot as the plan has it, by month.</param>
    /// <param name="recorded">What the records say went out of the plot, by month.</param>
    public static IReadOnlyList<Monthly<ComparedPlotSums>> PlotByMonth(Month first, Month last, IReadOnlyDictionary<Month, ProjectedPlot> planned, IEnumerable<Monthly<RecordedPlotSums>> recorded)
    {
        ArgumentNullException.ThrowIfNull(planned);
        ArgumentNullException.ThrowIfNull(recorded);

        if (first > last)
        {
            throw new ArgumentException($"The months asked for run from {first} to {last}. The first month is the last one or one before it.", nameof(last));
        }

        var real = recorded.ToDictionary(month => month.Month, month => month.Sums);
        var months = new List<Monthly<ComparedPlotSums>>();

        for (var month = first; month <= last; month = month.AddMonths(1))
        {
            var plan = planned.GetValueOrDefault(month);
            var records = real.GetValueOrDefault(month);
            var lines = LinesOf(plan?.Commitments, records?.Lines ?? []);
            var other = records?.Other ?? 0;

            months.Add(new Monthly<ComparedPlotSums>(month, new ComparedPlotSums(lines, other, new ComparedAmount(plan?.Spent, lines.Sum(line => line.Amount.Real) + other))));
        }

        return months;
    }

    // Each line of its own: what it said of the month, as often as it fell in it, and what the records say.
    // One the records name in a month it did not fall in has nothing planned there, and no plan at all where
    // the month has none.
    private static List<ById<ComparedAmount>> LinesOf(IEnumerable<ProjectedLine>? planned, IEnumerable<ById<decimal>> real)
    {
        var plannedLines = planned?.GroupBy(line => line.LineId).ToDictionary(line => line.Key, line => line.Sum(fell => fell.Amount)) ?? [];
        var realLines = real.GroupBy(line => line.Id).ToDictionary(line => line.Key, line => line.Sum(part => part.Amount));

        return [.. plannedLines.Keys.Union(realLines.Keys).Order()
            .Select(lineId => new ById<ComparedAmount>(lineId, new ComparedAmount(planned is null ? null : plannedLines.GetValueOrDefault(lineId), realLines.GetValueOrDefault(lineId))))];
    }

    // What came back into a plot is taken off what went out of it, and is not counted as having come in.
    private static ComparedSums Of(IReadOnlyList<int> plotIds, ProjectedPool? planned, RecordedSums real)
    {
        var plots = plotIds
            .Select(plotId => new ById<ComparedAmount>(plotId, new ComparedAmount(planned?.Of(plotId)?.Spent, real.Plots.Of(plotId))))
            .ToList();
        var elsewhere = real.Plots.Where(plot => !plotIds.Contains(plot.Id)).Sum(plot => plot.Amount) + real.NoPlot;

        var incomes = LinesOf(planned?.Incomes, real.Incomes);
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
            real.Moved)
        {
            TransferredIn = real.TransferredIn,
            TransferredOut = real.TransferredOut
        };
    }
}