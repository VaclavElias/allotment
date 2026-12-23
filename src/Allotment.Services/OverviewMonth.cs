namespace Allotment.Services;

/// <summary>
/// One month of every pool the user sees whose plan has started by then, added up in the summary currency.
/// </summary>
public sealed record OverviewMonth(Month Month, OverviewSums Sums);