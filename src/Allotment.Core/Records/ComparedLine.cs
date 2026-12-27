namespace Allotment.Core;

/// <summary>
/// A row of a table that sets a plan beside its records, with how its amount is read from a month's sums and
/// from the total's: a row that is no plot's of a pool's table, and every row of a plot's.
/// </summary>
/// <param name="Key">What tells the row from the others.</param>
/// <param name="Name">What the row is called.</param>
/// <param name="Of">The row's amount, of a month's sums or of the total's.</param>
public sealed record ComparedLine<TSums>(string Key, string Name, Func<TSums, ComparedAmount> Of)
{
    /// <summary>
    /// Less than planned is marked, once the month is over, and not more: the row is of what comes in.
    /// </summary>
    public bool IsIncome { get; init; }

    /// <summary>
    /// The plan says nothing of the row: only what the records say is shown.
    /// </summary>
    public bool IsRealAlone { get; init; }

    /// <summary>
    /// An amount above zero takes a plus.
    /// </summary>
    public bool IsSigned { get; init; }

    /// <summary>
    /// The row is one of the sums the others lead to, and is written heavier.
    /// </summary>
    public bool IsStrong { get; init; }

    /// <summary>
    /// What the row adds up, said under the pointer.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// The tab of the pool's page the row's name leads to, where it leads anywhere.
    /// </summary>
    public PoolTab? LeadsTo { get; init; }

    /// <summary>
    /// The row has rows of what it is made of, which an arrow beside its name shows and hides.
    /// </summary>
    public bool HasParts { get; init; }

    /// <summary>
    /// The row is one of those, and stands a step in.
    /// </summary>
    public bool IsPart { get; init; }
}