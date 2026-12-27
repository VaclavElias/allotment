namespace Allotment.Core;

/// <summary>
/// An account at a bank as a page is handed it: what it is, what it was said to hold and on which day, and
/// what its records make of that. It is read and never stored.
/// </summary>
public sealed record BankAccountSummary
{
    public required int Id { get; init; }

    public required int PoolId { get; init; }

    public required string Name { get; init; }

    public required string Currency { get; init; }

    /// <summary>
    /// The last four digits of its number, which a statement is matched by; null where none were said.
    /// </summary>
    public string? NumberEnd { get; init; }

    /// <summary>
    /// What the account was said to hold at the end of <see cref="StatedOn"/>.
    /// </summary>
    public decimal StatedBalance { get; init; }

    public DateOnly StatedOn { get; init; }

    /// <summary>
    /// What the account holds after every record it has: what was said for its day and the records of the
    /// days after it.
    /// </summary>
    public decimal Balance { get; init; }

    /// <summary>
    /// How many records it has.
    /// </summary>
    public int Records { get; init; }

    /// <summary>
    /// The day of its last record; null while it has none.
    /// </summary>
    public DateOnly? LastDate { get; init; }

    /// <summary>
    /// What the account holds, in its own currency.
    /// </summary>
    public Money Holds => new(Balance, Currency);
}