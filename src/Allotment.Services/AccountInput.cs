namespace Allotment.Services;

/// <summary>
/// What a user says of an account at a bank when it is created or changed: everything but its pool, which it
/// keeps for good.
/// </summary>
public sealed record AccountInput
{
    public required string Name { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency the account's records are in, which need not be the pool's.
    /// </summary>
    public required string Currency { get; init; }

    /// <summary>
    /// The last four digits of the account's number, or null: no more of the number is kept.
    /// </summary>
    public string? NumberEnd { get; init; }

    /// <summary>
    /// What the account holds now, after every record it has, in <see cref="Currency"/>. What it held before
    /// its first record is worked out from it.
    /// </summary>
    public decimal Balance { get; init; }
}