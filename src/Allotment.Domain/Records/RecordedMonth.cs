namespace Allotment.Domain.Records;

/// <summary>
/// What the records say of one month of a pool.
/// </summary>
/// <param name="Month">The month.</param>
/// <param name="Sums">What really came in and went out in it.</param>
public sealed record RecordedMonth(Month Month, RecordedSums Sums);