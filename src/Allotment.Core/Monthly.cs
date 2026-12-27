namespace Allotment.Core;

/// <summary>
/// One month with its sums: of a pool or a plot as the plan has it, of what the records say, or of the two
/// set side by side. The sums say what they are of; the month is the same thing in each.
/// </summary>
/// <param name="Month">The month.</param>
/// <param name="Sums">What is said of it.</param>
public sealed record Monthly<TSums>(Month Month, TSums Sums);