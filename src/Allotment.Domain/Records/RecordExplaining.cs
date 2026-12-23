namespace Allotment.Domain.Records;

/// <summary>
/// What can be said of a record, and what is said of one when nobody says anything (D44, D45): the sums of
/// explaining that need no database.
/// </summary>
public static class RecordExplaining
{
    /// <summary>
    /// What a record of this amount is until something is said of it (Q21): money in is the pool's income,
    /// and money out is not explained.
    /// </summary>
    public static RecordExplanation StartsAs(decimal amount) => amount > 0 ? RecordExplanation.Income : RecordExplanation.None;

    /// <summary>
    /// Whether the record is still as it started: money out that is not explained, or money in that is the
    /// income it began as. Only such a record is taken by a rule or offered a planned line.
    /// </summary>
    public static bool IsOpen(Record record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return record.Explanation == StartsAs(record.Amount);
    }

    /// <summary>
    /// Whether a record of this amount can be explained in this way: only money in is income, an income is
    /// the line of money in and a commitment the line of money out. A transfer and plots take both, since a
    /// refund is money in that goes back to its plot.
    /// </summary>
    public static bool Fits(RecordExplanation explanation, decimal amount, PlannedLineKind? lineKind = null) => explanation switch
    {
        RecordExplanation.Income => amount > 0,
        RecordExplanation.Line => lineKind == (amount > 0 ? PlannedLineKind.Income : PlannedLineKind.Commitment),
        _ => true
    };

    /// <summary>
    /// The rule that explains a record with this description and this amount, or null when none does. Of the
    /// rules that find it and fit it, the one with the longest text is the most particular and wins, and of
    /// two as long the one that comes first in the pool. A rule that leads to a line is loaded with it.
    /// </summary>
    public static RecordRule? RuleFor(string description, decimal amount, IEnumerable<RecordRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        return rules
            .Where(rule => rule.Pattern.Matches(description, amount) && Fits(rule.Explanation, amount, rule.Line?.Kind))
            .OrderByDescending(rule => rule.Contains.Trim().Length)
            .ThenBy(rule => rule.Position)
            .ThenBy(rule => rule.Id)
            .FirstOrDefault();
    }
}