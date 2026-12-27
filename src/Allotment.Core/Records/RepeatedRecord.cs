namespace Allotment.Core;

/// <summary>
/// One of the records something that repeats was seen with: enough to say when they came and to give them to
/// the planned line that is made of them.
/// </summary>
public sealed record RepeatedRecord(int Id, DateOnly Date, decimal Amount);