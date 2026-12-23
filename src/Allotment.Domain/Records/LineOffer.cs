namespace Allotment.Domain.Records;

/// <summary>
/// A planned line that a record looks like the payment of (D49). It is sure when the amounts are the same,
/// and only likely when they are close.
/// </summary>
public sealed record LineOffer(PlannedLine Line, bool IsSure);