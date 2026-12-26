namespace Allotment.Domain.Records;

/// <summary>
/// The plan of one plot set beside the records, of a month or of several, in its pool's currency: what went
/// out of it, commitment by commitment, and what went out with no commitment.
/// </summary>
/// <param name="Lines">The commitments the plan or the records say something of, each of its own, by the line's id.</param>
/// <param name="Other">What the records say went out of the plot with no commitment, less what came back into it.</param>
/// <param name="WentOut">What the plot's commitments said, and all that went out of it.</param>
public sealed record ComparedPlotSums(IReadOnlyList<ComparedLine> Lines, decimal Other, ComparedAmount WentOut)
{
    /// <summary>
    /// Nothing planned and no records.
    /// </summary>
    public static ComparedPlotSums None { get; } = new([], 0, default);

    /// <summary>
    /// The plan says something of these months: the plot had started by then.
    /// </summary>
    public bool IsPlanned => WentOut.Planned is not null;

    /// <summary>
    /// A commitment's amounts; nothing planned and nothing recorded for a line that is not among them.
    /// </summary>
    public ComparedAmount OfLine(int lineId) => Lines.FirstOrDefault(line => line.LineId == lineId)?.Amount ?? default;

    /// <summary>
    /// Several sums as one, as the months of a year are.
    /// </summary>
    public static ComparedPlotSums Of(IEnumerable<ComparedPlotSums> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        var all = parts.ToList();

        return new ComparedPlotSums(
            [.. all.SelectMany(sums => sums.Lines).GroupBy(line => line.LineId).Select(line => new ComparedLine(line.Key, ComparedAmount.Of(line.Select(month => month.Amount))))],
            all.Sum(sums => sums.Other),
            ComparedAmount.Of(all.Select(sums => sums.WentOut)));
    }
}