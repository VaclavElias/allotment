namespace Allotment.Domain.Planning;

/// <summary>
/// A pool as the projection sees it: its currency, the month its plan starts in and the remainder it opens with.
/// </summary>
public sealed record PlanPool(int Id, string Currency, Month StartsOn, decimal OpeningRemainder = 0);