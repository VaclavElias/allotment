namespace Allotment.Core;

/// <summary>
/// The order the plots stand in where a pool's plan is set beside its records: the one they were added in,
/// which comes first, until another is picked.
/// </summary>
public enum PlotOrder
{
    Added,
    Name,
    Total,
    Plan,
    OverPlan
}