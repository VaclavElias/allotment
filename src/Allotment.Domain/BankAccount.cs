namespace Allotment.Domain;

/// <summary>
/// An account of a pool at a bank: a current account, a savings account or a card. Its records are what really
/// came in and went out.
/// </summary>
public class BankAccount
{
    public const int NameMaxLength = 200;

    public const int NumberEndLength = 4;

    public int Id { get; set; }

    public int PoolId { get; set; }

    public Pool? Pool { get; set; }

    public required string Name { get; set; }

    /// <summary>
    /// The ISO 4217 code of the currency the account's records are in, which starts as its pool's.
    /// </summary>
    public required string Currency { get; set; }

    /// <summary>
    /// The last four digits of the account's number, which tell two accounts apart and say when a statement
    /// is another account's; null while nobody gave them. No more of the number is kept.
    /// </summary>
    public string? NumberEnd { get; set; }

    /// <summary>
    /// What the account held at the end of <see cref="StatedOn"/>, as the user or a statement said: what it
    /// holds now is that and the records of the days after.
    /// </summary>
    public decimal StatedBalance { get; set; }

    /// <summary>
    /// The day <see cref="StatedBalance"/> is said for. A record of that day or of one before it is in it
    /// already, whenever it is typed in or read.
    /// </summary>
    public DateOnly StatedOn { get; set; }

    /// <summary>
    /// The account's place among its pool's accounts, lowest first.
    /// </summary>
    public int Position { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// What the database writes with every change of the row, for a save that depends on what it read to
    /// name. None does yet: of two saves the last one wins.
    /// </summary>
    public byte[] Version { get; set; } = [];

    public List<Record> Records { get; } = [];

    public List<StatementImport> Imports { get; } = [];
}