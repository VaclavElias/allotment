using System.Linq.Expressions;

namespace Allotment.Services;

/// <summary>
/// The database's side of the one way a record is open (D67): what <c>RecordExplaining.StartsAs</c> and
/// <c>RecordExplaining.IsOpen</c> say in code, said so that a query and a statement can ask it. A test sets
/// the two side by side.
/// </summary>
internal static class OpenRecords
{
    /// <summary>
    /// What a record starts as, by the sign of its amount, and goes back to when what was said of it is
    /// taken away: money in is the pool's income, and money out is not explained.
    /// </summary>
    internal static Expression<Func<Record, RecordExplanation>> StartsAs { get; } =
        record => record.Amount > 0 ? RecordExplanation.Income : RecordExplanation.None;

    /// <summary>
    /// The records that are still as they started, of which nobody said anything: only such a record is
    /// taken by a rule or offered a planned line.
    /// </summary>
    internal static IQueryable<Record> Open(this IQueryable<Record> records) =>
        records.Where(record => (record.Amount > 0 && record.Explanation == RecordExplanation.Income)
            || (record.Amount <= 0 && record.Explanation == RecordExplanation.None));
}