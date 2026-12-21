namespace Allotment.Domain.Planning;

/// <summary>
/// One month of the projection: every pool whose plan has started by then.
/// </summary>
public sealed record ProjectedMonth(Month Month, IReadOnlyList<ProjectedPool> Pools);