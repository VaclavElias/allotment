namespace Allotment.Services;

/// <summary>
/// What a user says of a planned line when it is created or changed: everything but its pool and its kind,
/// which it keeps for good.
/// </summary>
public sealed record PlannedLineInput
{
    public required string Name { get; init; }

    public required decimal Amount { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency the amount is in, which need not be the pool's.
    /// </summary>
    public required string Currency { get; init; }

    /// <summary>
    /// The first date the line falls on.
    /// </summary>
    public required DateOnly StartsOn { get; init; }

    /// <summary>
    /// 0 for once, 1 for every month, 12 for every year.
    /// </summary>
    public int IntervalMonths { get; init; }

    public DateOnly? EndsOn { get; init; }

    /// <summary>
    /// The plots a commitment goes out of; an income has none.
    /// </summary>
    public IReadOnlyList<PlannedShareInput> Shares { get; init; } = [];
}