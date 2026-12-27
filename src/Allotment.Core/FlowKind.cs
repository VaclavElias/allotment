namespace Allotment.Core;

/// <summary>
/// What a part of a flow stands for, which decides how it is drawn.
/// </summary>
public enum FlowKind
{
    /// <summary>
    /// Money of the pool itself: an income, a commitment, what a line says.
    /// </summary>
    Line,

    /// <summary>
    /// Another pool.
    /// </summary>
    Pool,

    /// <summary>
    /// A plot.
    /// </summary>
    Plot,

    /// <summary>
    /// What has no purpose, as what is not allotted has none, and what the accounts kept.
    /// </summary>
    Plain,

    /// <summary>
    /// What nobody explained yet: something left to do.
    /// </summary>
    Unexplained
}