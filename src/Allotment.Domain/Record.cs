namespace Allotment.Domain;

/// <summary>
/// One row of an account: what really came in or went out on a day, read from a statement or typed by hand.
/// </summary>
public class Record
{
    public const int DescriptionMaxLength = 500;

    public const int BankTypeMaxLength = 100;

    public const int NoteMaxLength = 500;

    public int Id { get; set; }

    public int BankAccountId { get; set; }

    public BankAccount? BankAccount { get; set; }

    /// <summary>
    /// The import the record came with; null for one typed by hand.
    /// </summary>
    public int? ImportId { get; set; }

    public StatementImport? Import { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>
    /// The description as the bank gave it, or as the user typed it.
    /// </summary>
    public required string Description { get; set; }

    /// <summary>
    /// The bank's own word for the kind of the transaction, where its statement has one.
    /// </summary>
    public string? BankType { get; set; }

    /// <summary>
    /// The amount in the account's currency: above zero for money in and below it for money out.
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// What the account held after the record, where the statement says so.
    /// </summary>
    public decimal? Balance { get; set; }

    /// <summary>
    /// A note of the user's.
    /// </summary>
    public string? Note { get; set; }

    /// <summary>
    /// The key of the statement's row the record was read from, which says the row was read before; null for
    /// a record typed by hand.
    /// </summary>
    public string? RowKey { get; set; }

    public RecordExplanation Explanation { get; set; }

    /// <summary>
    /// The planned line the record pays or is, where <see cref="Explanation"/> is <see cref="RecordExplanation.Line"/>.
    /// </summary>
    public int? PlannedLineId { get; set; }

    public PlannedLine? Line { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// What the database writes with every change of the row, for a save that depends on what it read to
    /// name. None does yet: of two saves the last one wins.
    /// </summary>
    public byte[] Version { get; set; } = [];

    /// <summary>
    /// The plots the record is given to, where <see cref="Explanation"/> is <see cref="RecordExplanation.Plots"/>.
    /// </summary>
    public List<RecordShare> Shares { get; } = [];
}