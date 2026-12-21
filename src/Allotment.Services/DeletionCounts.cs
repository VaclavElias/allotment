namespace Allotment.Services;

/// <summary>
/// What goes when a pool or a plot is deleted, for the question that is asked first: the plots, the planned
/// lines, those of other pools that are left with no share included, and the rules.
/// </summary>
public readonly record struct DeletionCounts(int Plots, int Lines, int Rules);