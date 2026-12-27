namespace Allotment.Core;

/// <summary>
/// A record as <see cref="LineOffers"/> and <see cref="Repeats"/> look at it, read for them alone: with the
/// currency of its account beside it, so that neither depends on what a record was loaded with.
/// </summary>
/// <param name="Id">The record's id.</param>
/// <param name="Date">Its day.</param>
/// <param name="Description">What the bank said of it.</param>
/// <param name="Amount">Above zero for money in, below it for money out.</param>
/// <param name="Currency">The currency of its account.</param>
/// <param name="Explanation">What it was said to be.</param>
public sealed record CandidateRecord(int Id, DateOnly Date, string Description, decimal Amount, string Currency, RecordExplanation Explanation)
{
    /// <summary>
    /// The plots it is given to, those the user sees.
    /// </summary>
    public IReadOnlyList<int> PlotIds { get; init; } = [];

    /// <summary>
    /// True where a part of it is given to a plot of a pool the user has no access to.
    /// </summary>
    public bool HasPartElsewhere { get; init; }
}