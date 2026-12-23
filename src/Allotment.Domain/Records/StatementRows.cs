namespace Allotment.Domain.Records;

/// <summary>
/// What a statement adds to an account that has been read into before (D42).
/// </summary>
public static class StatementRows
{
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
}