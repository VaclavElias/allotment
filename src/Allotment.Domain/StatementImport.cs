namespace Allotment.Domain;

/// <summary>
/// One reading of a statement file into an account. The file itself is not kept: only who read it, with which
/// bank's reader, how many rows it had, and the records that came of it, which go when the import is taken back.
/// </summary>
public class StatementImport
{
    public const int ReaderMaxLength = 100;

    public int Id { get; set; }

    public int BankAccountId { get; set; }

    public BankAccount? BankAccount { get; set; }

    /// <summary>
    /// The user who read the file; null once that user is gone.
    /// </summary>
    public int? UserId { get; set; }

    public User? User { get; set; }

    /// <summary>
    /// The name of the reader that knew the file: the bank's.
    /// </summary>
    public required string Reader { get; set; }

    /// <summary>
    /// How many rows the file had.
    /// </summary>
    public int RowsRead { get; set; }

    /// <summary>
    /// How many of them the account did not have yet and became records.
    /// </summary>
    public int RowsNew { get; set; }

    /// <summary>
    /// The day of the file's oldest row; null for a file with no rows.
    /// </summary>
    public DateOnly? FirstDate { get; set; }

    /// <summary>
    /// The day of the file's newest row; null for a file with no rows.
    /// </summary>
    public DateOnly? LastDate { get; set; }

    public DateTime ImportedAt { get; set; }

    public List<Record> Records { get; } = [];
}