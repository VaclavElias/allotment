namespace Allotment.Domain;

/// <summary>
/// What a record is: how the money that really moved is set against the plan.
/// </summary>
public enum RecordExplanation
{
    /// <summary>
    /// Nobody said yet.
    /// </summary>
    None,

    /// <summary>
    /// The record pays a planned line, or is one that came in, and takes the line's shares.
    /// </summary>
    Line,

    /// <summary>
    /// The record is given to plots by shares of its own: what the plan did not know.
    /// </summary>
    Plots,

    /// <summary>
    /// The record is the pool's income, with no line that expected it.
    /// </summary>
    Income,

    /// <summary>
    /// The record moves money between the user's own accounts: nobody's income and nobody's spending. It is a
    /// mark on this record alone: nothing ties it to the record at the other end, in the other account.
    /// </summary>
    Transfer
}