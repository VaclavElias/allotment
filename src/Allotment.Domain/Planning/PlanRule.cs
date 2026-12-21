namespace Allotment.Domain.Planning;

/// <summary>
/// An allotment rule as the projection sees it: each month from its first to its last, it takes from its pool's
/// remainder and gives to its plot, which can be a plot of another pool.
/// </summary>
public sealed record PlanRule(int Id, int PoolId, int PlotId, AllotmentRuleKind Kind, Month From)
{
    /// <summary>
    /// What a fixed rule gives each month.
    /// </summary>
    public Money? Amount { get; init; }

    /// <summary>
    /// The part of the pool's income of the month that a percentage rule gives, 10 for a tenth.
    /// </summary>
    public decimal? Percentage { get; init; }

    /// <summary>
    /// The last month the rule is in force; null while it has no end.
    /// </summary>
    public Month? Until { get; init; }

    /// <summary>
    /// The rule's place among the rules: a lower one is worked out first.
    /// </summary>
    public int Position { get; init; }
}