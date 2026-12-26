namespace Allotment.Services;

/// <summary>
/// How many records of a pool's accounts were said to be what: by the id of the planned line each pays or is,
/// and by the id of each plot one is given to itself. A line or a plot with no record is not in it.
/// </summary>
public sealed record RecordUses(IReadOnlyDictionary<int, int> ByLine, IReadOnlyDictionary<int, int> ByPlot)
{
    /// <summary>
    /// The records that pay or are a planned line.
    /// </summary>
    public int OfLine(int lineId) => ByLine.GetValueOrDefault(lineId);

    /// <summary>
    /// The records that are given to a plot themselves, and not through a commitment.
    /// </summary>
    public int OfPlot(int plotId) => ByPlot.GetValueOrDefault(plotId);
}