namespace Allotment.Domain.Records;

/// <summary>
/// What the plan said of one planned line and what the records say of it: an income of a pool, or a
/// commitment's share out of one plot.
/// </summary>
/// <param name="LineId">The planned line's id.</param>
/// <param name="Amount">What the line said of the months, and what the records that were said to be it, or to pay it, add up to.</param>
public sealed record ComparedLine(int LineId, ComparedAmount Amount);