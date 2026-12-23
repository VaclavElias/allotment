namespace Allotment.Services;

/// <summary>
/// What a user says of a record typed by hand when it is created or changed: everything but its account,
/// which it keeps for good.
/// </summary>
public sealed record RecordInput
{
    public required DateOnly Date { get; init; }

    public required string Description { get; init; }

    /// <summary>
    /// The amount in the account's currency: above zero for money in and below it for money out.
    /// </summary>
    public required decimal Amount { get; init; }

    public string? Note { get; init; }
}