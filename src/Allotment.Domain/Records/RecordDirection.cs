namespace Allotment.Domain.Records;

/// <summary>
/// Which way the money of a record went, for a rule that is about one way only.
/// </summary>
public enum RecordDirection
{
    /// <summary>
    /// Money in and money out alike.
    /// </summary>
    Any,

    /// <summary>
    /// Money in: an amount above zero.
    /// </summary>
    In,

    /// <summary>
    /// Money out: an amount below zero.
    /// </summary>
    Out
}