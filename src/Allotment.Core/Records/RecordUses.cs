namespace Allotment.Core;

/// <summary>
/// What leads to the planned lines and the plots of a pool, counted: the records of the pool's accounts, by
/// the id of the planned line each pays or is and by the id of each plot one is given to itself, and the
/// pool's record rules, by the id of the line or the plot each leads to. A line or a plot with none is not in
/// it, nor a plot the user does not see.
/// </summary>
public sealed record RecordUses(IReadOnlyDictionary<int, int> ByLine, IReadOnlyDictionary<int, int> ByPlot, IReadOnlyDictionary<int, int> RulesByLine, IReadOnlyDictionary<int, int> RulesByPlot)
{
    /// <summary>
    /// The records that pay or are a planned line.
    /// </summary>
    public int OfLine(int lineId) => ByLine.GetValueOrDefault(lineId);

    /// <summary>
    /// The records that are given to a plot themselves, and not through a commitment.
    /// </summary>
    public int OfPlot(int plotId) => ByPlot.GetValueOrDefault(plotId);

    /// <summary>
    /// The record rules that lead to a planned line.
    /// </summary>
    public int RulesOfLine(int lineId) => RulesByLine.GetValueOrDefault(lineId);

    /// <summary>
    /// The record rules that lead to a plot.
    /// </summary>
    public int RulesOfPlot(int plotId) => RulesByPlot.GetValueOrDefault(plotId);
}