namespace Allotment.Domain;

/// <summary>
/// What a planned line is: an income into a pool, or a commitment out of plots.
/// </summary>
public enum PlannedLineKind
{
    Income,
    Commitment
}