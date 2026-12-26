namespace Allotment.Domain.Records;

/// <summary>
/// What the records say went out of one plot in a month, in one currency.
/// </summary>
/// <param name="Month">The month.</param>
/// <param name="Lines">The plot's part of what paid each commitment, by the line's id.</param>
/// <param name="Other">
/// The plot's part of what was given to plots with no commitment, less what came back so: below zero where
/// more came back.
/// </param>
public sealed record RecordedPlotMonth(Month Month, IReadOnlyList<RecordedAmount> Lines, decimal Other);