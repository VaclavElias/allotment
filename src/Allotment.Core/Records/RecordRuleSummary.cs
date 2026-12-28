namespace Allotment.Core;

/// <summary>
/// A record rule as a row of the pool's rules shows it, read for the signed-in user: its words, the records it
/// is about, where it leads and how many records it explains. Where it leads is said as far as that user sees
/// it: a plot of a pool the user has no access to is "another pool", with no name and no id (D66).
/// </summary>
public sealed record RecordRuleSummary
{
    public required int Id { get; init; }

    public required int PoolId { get; init; }

    /// <summary>
    /// The words it looks for: one phrase or several with commas between them.
    /// </summary>
    public required string Contains { get; init; }

    /// <summary>
    /// Whether it is about money in, money out or both.
    /// </summary>
    public RecordDirection Direction { get; init; }

    /// <summary>
    /// What it makes of a record: a line's payment, a plot's, income or a transfer.
    /// </summary>
    public required RecordExplanation Explanation { get; init; }

    /// <summary>
    /// The planned line it leads to, a line of its own pool; null where it leads to none.
    /// </summary>
    public NamedLine? Line { get; init; }

    /// <summary>
    /// The plot it leads to, where the user sees it; null where it leads to none or <see cref="IsElsewhere"/>.
    /// </summary>
    public NamedPlot? Plot { get; init; }

    /// <summary>
    /// True where it leads to a plot of a pool the user has no access to.
    /// </summary>
    public bool IsElsewhere { get; init; }

    /// <summary>
    /// How many of the pool's records it finds that are explained as it says, whoever said so: the rule,
    /// another one or a user. It is counted each time the rules are read and never stored: a record does not
    /// keep the rule that took it.
    /// </summary>
    public int Records { get; init; }
}