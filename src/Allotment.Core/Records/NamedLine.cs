namespace Allotment.Core;

/// <summary>
/// A planned line as a row names it: the line a record rule leads to.
/// </summary>
public sealed record NamedLine(int Id, string Name);