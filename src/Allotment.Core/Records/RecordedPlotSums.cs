namespace Allotment.Core;

/// <summary>
/// What the records say went out of one plot, in a month and in one currency.
/// </summary>
/// <param name="Lines">The plot's part of what paid each commitment, by the line's id.</param>
/// <param name="Other">
/// The plot's part of what was given to plots with no commitment, less what came back so: below zero where
/// more came back.
/// </param>
public sealed record RecordedPlotSums(IReadOnlyList<ById<decimal>> Lines, decimal Other);