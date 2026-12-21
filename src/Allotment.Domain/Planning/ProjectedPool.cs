namespace Allotment.Domain.Planning;

/// <summary>
/// A pool in one month, in its own currency: what came in, what its rules took, and the remainder at the
/// month's end, which can be below zero when the plan allots more than comes in.
/// </summary>
public sealed record ProjectedPool(
    int PoolId,
    decimal Income,
    decimal Allotted,
    decimal Remainder,
    IReadOnlyList<ProjectedLine> Incomes,
    IReadOnlyList<ProjectedAllotment> Allotments,
    IReadOnlyList<ProjectedPlot> Plots);