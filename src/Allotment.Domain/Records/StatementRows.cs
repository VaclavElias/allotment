namespace Allotment.Domain.Records;

/// <summary>
/// What a statement adds to an account that has been read into before (D42), and which of its rows the user
/// typed in by hand already.
/// </summary>
public static class StatementRows
{
    /// <summary>
    /// How many days lie at most between a record typed by hand and the statement's row of the same payment:
    /// a card payment is on the statement a few days after it was made, a weekend among them.
    /// </summary>
    public const int DaysApart = 4;

    /// <summary>
    /// The rows the account does not have yet, in the order they were given. <paramref name="held"/> says how
    /// many of the account's records have each key: of the rows that are alike in every column, as many are
    /// passed over as the account holds, and the rest are new. Two statements that overlap are so read once,
    /// and two payments of one day that look the same stay two.
    /// </summary>
    public static IReadOnlyList<StatementRow> NewAmong(IEnumerable<StatementRow> rows, IReadOnlyDictionary<string, int> held)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(held);

        var toPassOver = new Dictionary<string, int>(held);
        var added = new List<StatementRow>();

        foreach (var row in rows)
        {
            var key = row.Key;

            if (toPassOver.TryGetValue(key, out var count) && count > 0)
            {
                toPassOver[key] = count - 1;
            }
            else
            {
                added.Add(row);
            }
        }

        return added;
    }

    /// <summary>
    /// For each row, the id of the record typed by hand that is the same payment, or null where there is
    /// none: the same amount, at most <see cref="DaysApart"/> days from the row, the nearest day first and of
    /// two as near the earlier one. A typed record is one row's only, so two rows that look alike take two.
    /// </summary>
    public static IReadOnlyList<int?> TypedAmong(IReadOnlyList<StatementRow> rows, IEnumerable<TypedRecord> typed)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(typed);

        var free = typed.OrderBy(record => record.Date).ThenBy(record => record.Id).ToList();
        var found = new int?[rows.Count];

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];

            var nearest = free
                .Where(record => record.Amount == row.Amount && DaysBetween(record.Date, row.Date) <= DaysApart)
                .MinBy(record => DaysBetween(record.Date, row.Date));

            if (nearest is null) continue;

            free.Remove(nearest);
            found[index] = nearest.Id;
        }

        return found;
    }

    private static int DaysBetween(DateOnly one, DateOnly other) => Math.Abs(one.DayNumber - other.DayNumber);
}