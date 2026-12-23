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
    /// What the account held at the end of <see cref="BalanceDate"/>, in <see cref="Currency"/>.
    /// </summary>
    public decimal Balance { get; init; }

    /// <summary>
    /// The day <see cref="Balance"/> is said for, or null for today. The records of later days are added to
    /// it, and those of that day and of the days before are in it already.
    /// </summary>
    public DateOnly? BalanceDate { get; init; }
}