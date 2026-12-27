namespace Allotment.Core;

/// <summary>
/// A record as a row of a list shows it, read for the signed-in user: what the bank said, the account it is
/// in, what it was said to be, and of the line it pays and the plots it is given to what that user sees. It is
/// read for one user and never stored; whether that user may change it is the pool's to say.
/// </summary>
public sealed record RecordSummary
{
    public required int Id { get; init; }

    /// <summary>
    /// The account at a bank the record is in.
    /// </summary>
    public required int BankAccountId { get; init; }

    public required string BankAccountName { get; init; }

    /// <summary>
    /// The pool of the record's account.
    /// </summary>
    public required int PoolId { get; init; }

    /// <summary>
    /// The currency of the record's account, which the amount is in.
    /// </summary>
    public required string Currency { get; init; }

    public required DateOnly Date { get; init; }

    public required string Description { get; init; }

    /// <summary>
    /// Above zero for money in, below it for money out.
    /// </summary>
    public required decimal Amount { get; init; }

    public string? Note { get; init; }

    public RecordExplanation Explanation { get; init; }

    /// <summary>
    /// True for a record read from a statement: what the bank said of it stays, and it takes only a note.
    /// </summary>
    public bool IsFromStatement { get; init; }

    /// <summary>
    /// The planned line the record pays, or is; null where it has none.
    /// </summary>
    public RecordLine? Line { get; init; }

    /// <summary>
    /// The parts of a record that is given to plots, those of plots the user sees, by the plots' ids.
    /// </summary>
    public IReadOnlyList<RecordPart> Shares { get; init; } = [];

    /// <summary>
    /// True where a part of the record is given to a plot of a pool the user has no access to: the row says
    /// "another pool" of it, with no name and no amount (D66).
    /// </summary>
    public bool HasPartElsewhere { get; init; }

    /// <summary>
    /// The amount in the account's currency.
    /// </summary>
    public Money Money => new(Amount, Currency);

    /// <summary>
    /// Whether a planned line can be made of the record (<see cref="Repeats.CanBePlanned"/>).
    /// </summary>
    public bool CanBePlanned => Repeats.CanBePlanned(Amount, Explanation);
}