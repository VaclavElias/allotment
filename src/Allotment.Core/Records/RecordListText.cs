namespace Allotment.Core;

/// <summary>
/// What a list of records says above its rows: how many there are and what came in and went out among them,
/// and, where there are none, why.
/// </summary>
public static class RecordListText
{
    /// <summary>
    /// What came in and what went out among the records, for each currency their accounts keep. A transfer
    /// between the user's own accounts is neither, and is counted apart.
    /// </summary>
    public static string Sums(IReadOnlyList<RecordSummary> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        var transfers = records.Count(record => record.Explanation == RecordExplanation.Transfer);

        var sums = records
            .Where(record => record.Explanation != RecordExplanation.Transfer)
            .GroupBy(record => record.Currency)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group =>
            {
                var cameIn = group.Where(record => record.Amount > 0).Sum(record => record.Amount);
                var wentOut = -group.Where(record => record.Amount < 0).Sum(record => record.Amount);

                return (cameIn, wentOut) switch
                {
                    (> 0, > 0) => $"{new Money(cameIn, group.Key)} came in and {new Money(wentOut, group.Key)} went out",
                    (> 0, _) => $"{new Money(cameIn, group.Key)} came in",
                    _ => $"{new Money(wentOut, group.Key)} went out"
                };
            })
            .ToList();

        var moved = transfers == 0 ? null : $"{Plural.Of(transfers, "transfer is", "transfers are")} not counted";

        return string.Join("; ", moved is null ? sums : [.. sums, moved]);
    }

    /// <summary>
    /// The line above the rows. A list that holds a part of what was asked for, what a search found or one
    /// way of the money alone, says how many were found and their sums; a list of one month its sums; a list
    /// of every month how many it has, and that it shows the newest where it is cut short. Of the records
    /// that are not explained it says how many the pool has, where that is more than are listed.
    /// </summary>
    public static string Summary(IReadOnlyList<RecordSummary> records, RecordsShown shown, bool isNarrowed, bool isCutShort, int? unexplained)
    {
        ArgumentNullException.ThrowIfNull(records);

        var count = records.Count;

        if (isNarrowed)
        {
            return isCutShort
                ? $"The newest {count} found are shown: {Sums(records)}."
                : $"{Plural.Sentence(Plural.Of(count, "record", "records"))} found: {Sums(records)}.";
        }

        return shown switch
        {
            RecordsShown.Unexplained when isCutShort && unexplained is { } all && all > count =>
                $"{Plural.Sentence(Plural.Of(all, "record is", "records are"))} not explained yet: the newest {count} are shown, and the rest follow as these are explained.",
            RecordsShown.Unexplained => $"{Plural.Sentence(Plural.Of(count, "record is", "records are"))} not explained yet.",
            RecordsShown.All when isCutShort => $"The newest {count} records are shown: search to find an older one.",
            RecordsShown.All => $"{Plural.Sentence(Plural.Of(count, "record", "records"))}, of every month.",
            _ => $"{Sums(records)}."
        };
    }

    /// <summary>
    /// What stands in the place of the rows where there are none: which records were asked for, and that
    /// there is none of them.
    /// </summary>
    public static string Nothing(RecordsShown shown, RecordDirection direction, string? search, Month month, bool isOfPlot = false)
    {
        var where = shown switch
        {
            RecordsShown.Unexplained => "that is not explained yet",
            RecordsShown.All => null,
            _ => $"in {month.Name}"
        };

        var way = direction switch
        {
            RecordDirection.In => "in",
            RecordDirection.Out => "out",
            _ => null
        };

        var among = way is null ? null : $" among the money {way}";
        var found = where is null ? null : $" {where}";

        if (RecordSearch.IsAny(search)) return $"No record{found}{(isOfPlot ? " of the plot" : null)} has \"{search?.Trim()}\"{among}.";

        if (isOfPlot) return $"No record{found} is given to the plot or pays a commitment out of it{among}.";

        var moved = direction == RecordDirection.In ? "came in" : "went out";

        return (shown, way) switch
        {
            (RecordsShown.Unexplained, null) => "Every record is explained.",
            (RecordsShown.Unexplained, _) => $"No money {way} waits to be explained.",
            (RecordsShown.All, null) => "No records yet.",
            (RecordsShown.All, _) => $"No money {moved} yet.",
            (_, null) => $"No records in {month.Name}.",
            _ => $"No money {moved} in {month.Name}."
        };
    }
}