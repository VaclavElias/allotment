using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// What the records say went out of one plot in some months, in its pool's currency.
/// </summary>
/// <param name="Currency">The currency the amounts are in.</param>
/// <param name="Months">The months asked for in which a record touches the plot, the earliest first; none when a rate is missing.</param>
/// <param name="First">The month of the earliest record that touches the plot, of all there are; null when there is none.</param>
/// <param name="Last">The month of the latest.</param>
/// <param name="MissingRate">The currency a sum needed a rate for and found none; null when the months are there.</param>
public sealed record PlotRecorded(string Currency, IReadOnlyList<RecordedPlotMonth> Months, Month? First, Month? Last, string? MissingRate = null);