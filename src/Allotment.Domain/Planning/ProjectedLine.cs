namespace Allotment.Domain.Planning;

/// <summary>
/// A planned line as it fell in one month: an income into a pool, or one share of a commitment out of a plot,
/// in the currency of the pool it is listed under.
/// </summary>
public sealed record ProjectedLine(int LineId, DateOnly Date, decimal Amount);