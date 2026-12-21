namespace Allotment.Services;

/// <summary>
/// What a user says about an allotment rule, new or changed: the plot it gives to, how it works out what it
/// gives and the months it is in force.
/// </summary>
public sealed record AllotmentRuleInput
{
    public required int PlotId { get; init; }

    public required AllotmentRuleKind Kind { get; init; }

    /// <summary>
    /// What a fixed rule gives each month, in <see cref="Currency"/>; left out of every other kind.
    /// </summary>
    public decimal? Amount { get; init; }

    public string? Currency { get; init; }

    /// <summary>
    /// The part of the pool's income of the month that a percentage rule gives, 10 for a tenth; left out of
    /// every other kind.
    /// </summary>
    public decimal? Percentage { get; init; }

    public required Month FromMonth { get; init; }

    /// <summary>
    /// The last month the rule is in force; null while it has no end.
    /// </summary>
    public Month? UntilMonth { get; init; }
}