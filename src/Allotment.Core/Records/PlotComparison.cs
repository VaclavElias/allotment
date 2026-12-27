namespace Allotment.Core;

/// <summary>
/// A year of a plot, its plan beside the records, in its pool's currency.
/// </summary>
/// <param name="Plot">The plot, as the user is handed it.</param>
/// <param name="Currency">The currency the amounts are in.</param>
/// <param name="Year">The year.</param>
/// <param name="Months">The twelve months of the year; none when a rate is missing.</param>
/// <param name="Now">The month it is now: a month after it has not begun.</param>
/// <param name="First">The month of the earliest record that touches the plot, of all there are; null when there is none.</param>
/// <param name="Last">The month of the latest.</param>
/// <param name="LineNames">The names of the commitments that go out of the plot, by the line's id.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none; null when the months are there.</param>
public sealed record PlotComparison(PlotSummary Plot, string Currency, int Year, IReadOnlyList<Monthly<ComparedPlotSums>> Months, Month Now, Month? First, Month? Last, IReadOnlyDictionary<int, string> LineNames, string? MissingRate = null)
{
    /// <summary>
    /// The months of the year that have begun, as one: a month ahead has no record to set its plan beside.
    /// </summary>
    public ComparedPlotSums SoFar { get; } = ComparedPlotSums.Of(Months.Where(month => month.Month <= Now).Select(month => month.Sums));

    /// <summary>
    /// Of the months that have begun, those the plan says something of, as one: what a total is marked by.
    /// </summary>
    public ComparedPlotSums PlannedSoFar { get; } = ComparedPlotSums.Of(Months.Where(month => month.Month <= Now && month.Sums.IsPlanned).Select(month => month.Sums));

    /// <summary>
    /// The row at the foot: all that went out of the plot.
    /// </summary>
    public static ComparedLine<ComparedPlotSums> WentOut { get; } = new("went-out", "Went out", sums => sums.WentOut) { IsStrong = true, Title = "The rows above, added up" };

    /// <summary>
    /// What follows a total's planned amount where the plot's plan starts within the year: the month it is of
    /// from, as in " from Mar".
    /// </summary>
    public string? TotalNote => Months.FirstOrDefault(month => month.Sums.IsPlanned)?.Month is { Number: > 1 } start ? $" from {start.Abbreviation}" : null;

    /// <summary>
    /// The years that can be shown: from the first record that touches the plot to this year.
    /// </summary>
    public PeriodRange Years => new(new Month(Math.Min(Now.Year, First?.Year ?? Now.Year), 1), Now, Now);

    /// <summary>
    /// The rows: the commitments the year's months say something of, by name, which lead to the lines of the
    /// plot's pool, then what went out with no commitment, where there is any.
    /// </summary>
    public IReadOnlyList<ComparedLine<ComparedPlotSums>> Lines()
    {
        var lines = Months
            .SelectMany(month => month.Sums.Lines)
            .Select(line => line.Id)
            .Distinct()
            .Select(lineId => (LineId: lineId, Name: LineNames.GetValueOrDefault(lineId) ?? "A commitment"))
            .OrderBy(line => line.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(line => line.LineId)
            .Select(line => new ComparedLine<ComparedPlotSums>($"line-{line.LineId}", line.Name, sums => sums.OfLine(line.LineId)) { LeadsTo = PoolTab.Lines })
            .ToList();

        if (Months.Any(month => month.Sums.Other != 0))
        {
            lines.Add(new ComparedLine<ComparedPlotSums>("other", "No commitment", sums => new ComparedAmount(null, sums.Other)) { IsRealAlone = true, Title = "What records gave to the plot itself, less what came back into it" });
        }

        return lines;
    }
}