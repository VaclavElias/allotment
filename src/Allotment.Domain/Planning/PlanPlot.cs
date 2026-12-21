namespace Allotment.Domain.Planning;

/// <summary>
/// A plot as the projection sees it: the month it starts in, the balance it opens with, in its pool's currency,
/// and what it saves towards, when it does.
/// </summary>
public sealed record PlanPlot(int Id, int PoolId, Month StartsOn, decimal OpeningBalance = 0, decimal? Target = null, Month? TargetMonth = null);