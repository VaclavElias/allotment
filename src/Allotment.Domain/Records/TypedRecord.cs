namespace Allotment.Domain.Records;

/// <summary>
/// A record typed by hand, as <see cref="StatementRows.TypedAmong"/> looks at it: its id, its day and its
/// amount, above zero for money in and below it for money out.
/// </summary>
public sealed record TypedRecord(int Id, DateOnly Date, decimal Amount);