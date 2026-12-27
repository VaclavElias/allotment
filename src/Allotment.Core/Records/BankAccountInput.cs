namespace Allotment.Core;

/// <summary>
/// What a user says of an account at a bank when it is created or changed: everything but its pool, which it
/// keeps for good.
/// </summary>
public sealed record BankAccountInput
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

    /// <summary>
    /// The end of the number as it is kept: the blanks around it taken off, and null where nothing is left.
    /// </summary>
    public string? KeptNumberEnd => string.IsNullOrWhiteSpace(NumberEnd) ? null : NumberEnd.Trim();

    /// <summary>
    /// The sentence that says why this cannot be an account, or null where it can: a name that is empty or
    /// too long, a currency that is not offered, and of the number anything but its last four digits or
    /// nothing. That an account with records keeps its currency is the database's to say, and
    /// <c>BankAccountService</c> asks it.
    /// </summary>
    public string? Refusal()
    {
        if (TypedText.Refusal(Name, BankAccount.NameMaxLength, "name of an account") is { } name) return name;

        if (Currencies.Refusal(Currency) is { } currency) return currency;

        return KeptNumberEnd is { } end && (end.Length != BankAccount.NumberEndLength || !end.All(char.IsAsciiDigit))
            ? "Of an account's number only its last four digits are kept: type four digits, or nothing."
            : null;
    }
}