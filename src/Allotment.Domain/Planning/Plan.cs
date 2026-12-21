namespace Allotment.Domain.Planning;

/// <summary>
/// Everything the projection needs to work the months out: the pools, their plots, the planned lines, the
/// allotment rules and the rates, and which months are asked for. It holds no entity and reaches no database.
/// </summary>
public sealed record Plan
{
    /// <summary>
    /// The first month the projection gives. The months from a pool's start to this one are worked out too,
    /// as the plan says they went, and left out of the result.
    /// </summary>
    public required Month FirstMonth { get; init; }

    /// <summary>
    /// How many months the projection gives.
    /// </summary>
    public required int Months { get; init; }

    public IReadOnlyList<PlanPool> Pools { get; init; } = [];

    public IReadOnlyList<PlanPlot> Plots { get; init; } = [];

    public IReadOnlyList<PlanLine> Lines { get; init; } = [];

    public IReadOnlyList<PlanRule> Rules { get; init; } = [];

    public ExchangeRates Rates { get; init; } = ExchangeRates.None;
}