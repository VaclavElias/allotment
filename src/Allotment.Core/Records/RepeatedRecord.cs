namespace Allotment.Core;

/// <summary>
/// One of the records something that repeats was seen with: enough to say when they came and to give them to
/// the planned line that is made of them. What it was said to be is kept as the user saw it, so the line
/// takes it only while it is still that (D55).
/// </summary>
public sealed record RepeatedRecord(int Id, DateOnly Date, decimal Amount, RecordExplanation Explanation);