namespace Allotment.Domain.Records;

/// <summary>
/// One month of a pool, its plan beside its records.
/// </summary>
/// <param name="Month">The month.</param>
/// <param name="Sums">What the plan said of it and what the records say.</param>
public sealed record ComparedMonth(Month Month, ComparedSums Sums);