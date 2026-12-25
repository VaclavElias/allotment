namespace Allotment.Domain.Records;

/// <summary>
/// What the records say of one planned line or of one plot, in a month or in several.
/// </summary>
/// <param name="Id">The line's id, or the plot's.</param>
/// <param name="Amount">The amount, in the currency the sums were asked in.</param>
public sealed record RecordedAmount(int Id, decimal Amount);