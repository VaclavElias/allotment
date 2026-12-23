namespace Allotment.Domain;

/// <summary>
/// An account of a pool at a bank: a current account, a savings account or a card. Its records are what really
/// came in and went out.
/// </summary>
public class Account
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
    /// What the account held before the first of its records: what it holds now is that and the sum of its records.
    /// </summary>
    public decimal OpeningBalance { get; set; }

    /// <summary>
    /// The account's place among its pool's accounts, lowest first.
    /// </summary>
    public int Position { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<Record> Records { get; } = [];

    public List<StatementImport> Imports { get; } = [];
}