using Allotment.Core;

namespace Allotment.Infrastructure.Statements;

/// <summary>
/// What the readers of statement files in comma-separated values share: the headings of a file, a cell by its
/// heading, the end of an account's number and the order of the rows.
/// </summary>
internal static class StatementCells
{
    /// <summary>
    /// The cells of the file's first line, its headings: the rest of a large file is not read to know whose it is.
    /// </summary>
    internal static List<string>? Headings(string text)
    {
        var start = text.AsSpan().TrimStart("\uFEFF\r\n\t ");
        var end = start.IndexOfAny('\r', '\n');

        return Csv.Read((end < 0 ? start : start[..end]).ToString()).FirstOrDefault();
    }

    internal static bool Has(List<string> headings, IEnumerable<string> columns) => columns.All(column => IndexOf(headings, column) >= 0);

    internal static int IndexOf(List<string> headings, string column) =>
        headings.FindIndex(heading => string.Equals(heading.Trim(), column, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The cell under a heading, trimmed, and empty where the file has no such column or the row ends before it.
    /// </summary>
    internal static string Cell(List<string> line, int column) => column >= 0 && column < line.Count ? line[column].Trim() : "";

    /// <summary>
    /// All that is kept of an account's number (D48), and nothing where it does not end in four digits.
    /// </summary>
    internal static string? LastFourDigits(string? number) =>
        number is { Length: >= 4 } && number[^4..].All(char.IsAsciiDigit) ? number[^4..] : null;

    /// <summary>
    /// Turns the rows of a file that has its newest row first, also among the rows of one day, as banks write them.
    /// </summary>
    internal static void PutOldestFirst(List<StatementRow> rows)
    {
        if (rows.Count > 1 && rows[0].Date >= rows[^1].Date)
        {
            rows.Reverse();
        }
    }
}