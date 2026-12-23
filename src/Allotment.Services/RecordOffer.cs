namespace Allotment.Services;

/// <summary>
/// A record with the planned line it looks like the payment of (D49): offered, and applied only when the user
/// accepts it. It is sure when the amounts are the same and no other record of the month is offered the line.
/// </summary>
public sealed record RecordOffer(Record Record, PlannedLine Line, bool IsSure);