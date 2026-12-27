namespace Allotment.Core;

/// <summary>
/// Where a pool's money comes from and where it goes in a month or in a year, as a drawing shows it: the parts
/// of each side, and the sums in words, which is the drawing for whoever does not see it.
/// </summary>
public sealed record Flow(IReadOnlyList<FlowPart> ComesIn, IReadOnlyList<FlowPart> GoesTo, string Summary)
{
    /// <summary>
    /// True where neither side has a part, and there is nothing to draw.
    /// </summary>
    public bool IsEmpty => ComesIn.Count == 0 && GoesTo.Count == 0;

    /// <summary>
    /// True where a part says its money in another pool's currency too.
    /// </summary>
    public bool HasOther => ComesIn.Concat(GoesTo).Any(part => part.Other is not null);
}