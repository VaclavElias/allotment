namespace Allotment.Core;

/// <summary>
/// A record as the sums see it (<see cref="Recorded"/>): its day, its amount in the currency of its account,
/// and what it was said to be, with what that needs. It holds no entity, so nothing of it can be missing for
/// not having been loaded: a record that pays a line comes with the line, and one given to plots with them.
/// </summary>
/// <param name="Date">The day the bank gave it.</param>
/// <param name="Amount">Above zero for money in, below it for money out, in the currency of the record's account.</param>
/// <param name="Explanation">What the record was said to be.</param>
public sealed record CountedRecord(DateOnly Date, Money Amount, RecordExplanation Explanation)
{
    /// <summary>
    /// The planned line the record pays, or is, where it was said to; a record that was said to and has none
    /// here counts as not explained.
    /// </summary>
    public CountedLine? Line { get; init; }

    /// <summary>
    /// The plots the record itself is given to, all of them, also those the user does not see: the parts of
    /// every one decide what each comes to. A record that was said to be given to plots and has none here
    /// counts as not explained.
    /// </summary>
    public IReadOnlyList<PlotShare> Shares { get; init; } = [];
}