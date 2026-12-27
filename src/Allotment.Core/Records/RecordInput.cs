namespace Allotment.Core;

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

    /// <summary>
    /// The sentence that says why this cannot be a record of an account in the currency, or null where it
    /// can: a description that is empty or too long, a note that is too long, and an amount that is nothing
    /// once it is rounded to the currency.
    /// </summary>
    public string? Refusal(string currency) =>
        TypedText.Refusal(Description, Record.DescriptionMaxLength, "description")
        ?? RecordNotes.Refusal(Note)
        ?? (Currencies.Round(Amount, currency) == 0 ? "A record is money in or money out: its amount is not zero." : null);
}