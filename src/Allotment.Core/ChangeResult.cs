namespace Allotment.Core;

/// <summary>
/// How a change the user asked for ended (D53), as the service that was asked says it: the outcome, the
/// sentence for the user where it was refused, the row a create made, and of a change over several rows how
/// many it changed and how many it left. A change that would change nothing is not written and tells nobody.
/// </summary>
public sealed record ChangeResult
{
    private ChangeResult(ChangeOutcome outcome) => Outcome = outcome;

    public ChangeOutcome Outcome { get; }

    /// <summary>
    /// The sentence that says to the user why the change was refused; null for every other outcome.
    /// </summary>
    public string? Refusal { get; private init; }

    /// <summary>
    /// The id of the row a create made, or of the row that held what was asked for already; null for a
    /// change that makes nothing.
    /// </summary>
    public int? MadeId { get; private init; }

    /// <summary>
    /// How many rows were changed and stored, or deleted where that was the change.
    /// </summary>
    public int Changed { get; private init; }

    /// <summary>
    /// How many rows were left as they were because the change could not be made to them: they are gone,
    /// are not the user's to change, or the change does not fit them. A row that was as asked already counts
    /// as neither.
    /// </summary>
    public int Left { get; private init; }

    public bool IsStored => Outcome == ChangeOutcome.Stored;

    /// <summary>
    /// The change of one row is stored.
    /// </summary>
    public static ChangeResult Stored { get; } = new(ChangeOutcome.Stored) { Changed = 1 };

    public static ChangeResult Unchanged { get; } = new(ChangeOutcome.Unchanged);

    public static ChangeResult ChangedMeanwhile { get; } = new(ChangeOutcome.ChangedMeanwhile);

    public static ChangeResult Gone { get; } = new(ChangeOutcome.Gone);

    public static ChangeResult ReadOnly { get; } = new(ChangeOutcome.ReadOnly);

    /// <summary>
    /// A change that is refused, with the sentence that tells the user why.
    /// </summary>
    public static ChangeResult Refused(string sentence)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sentence);

        return new(ChangeOutcome.Refused) { Refusal = sentence };
    }

    /// <summary>
    /// A create that is stored, with the id of the row it made.
    /// </summary>
    public static ChangeResult Made(int id) => new(ChangeOutcome.Stored) { MadeId = id, Changed = 1 };

    /// <summary>
    /// A create that had nothing to write, with the id of the row that held what was asked for already.
    /// </summary>
    public static ChangeResult Had(int id) => new(ChangeOutcome.Unchanged) { MadeId = id };

    /// <summary>
    /// The result of a change over several rows, from what it counted: stored when any row was changed,
    /// <see cref="ChangeOutcome.Gone"/> when none was and some were left, and unchanged when every row was
    /// as asked already.
    /// </summary>
    public static ChangeResult Of(int changed, int left) =>
        new(changed > 0 ? ChangeOutcome.Stored : left > 0 ? ChangeOutcome.Gone : ChangeOutcome.Unchanged) { Changed = changed, Left = left };
}