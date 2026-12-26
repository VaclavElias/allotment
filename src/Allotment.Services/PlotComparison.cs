using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// A year of a plot, its plan beside the records, in its pool's currency.
/// </summary>
/// <param name="Plot">The plot, with its pool.</param>
/// <param name="Currency">The currency the amounts are in.</param>
/// <param name="Year">The year.</param>
/// <param name="Months">The twelve months of the year; none when a rate is missing.</param>
/// <param name="Now">The month it is now: a month after it has not begun.</param>
/// <param name="First">The month of the earliest record that touches the plot, of all there are; null when there is none.</param>
/// <param name="Last">The month of the latest.</param>
/// <param name="LineNames">The names of the commitments that go out of the plot, by the line's id.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none; null when the months are there.</param>
public sealed record PlotComparison(Plot Plot, string Currency, int Year, IReadOnlyList<ComparedPlotMonth> Months, Month Now, Month? First, Month? Last, IReadOnlyDictionary<int, string> LineNames, string? MissingRate = null)
{
    /// <summary>
    /// The months of the year that have begun, as one: a month ahead has no record to set its plan beside.
    /// </summary>
    public ComparedPlotSums SoFar { get; } = ComparedPlotSums.Of(Months.Where(month => month.Month <= Now).Select(month => month.Sums));

    /// <summary>
    /// Of the months that have begun, those the plan says something of, as one: what a total is marked by.
    /// </summary>
    public ComparedPlotSums PlannedSoFar { get; } = ComparedPlotSums.Of(Months.Where(month => month.Month <= Now && month.Sums.IsPlanned).Select(month => month.Sums));
}