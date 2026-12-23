namespace Allotment.Services;

/// <summary>
/// What goes when a pool or a plot is deleted, for the question that is asked first: the plots, the planned
/// lines, those of other pools that are left with no share included, and the rules, and with a pool its
/// accounts at a bank and their records. A plot takes no record with it: a record given to it alone is
/// unexplained again.
/// </summary>
public readonly record struct DeletionCounts(int Plots, int Lines, int Rules, int Accounts = 0, int Records = 0);