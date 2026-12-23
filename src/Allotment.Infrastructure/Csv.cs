using System.Text;

namespace Allotment.Infrastructure;

/// <summary>
/// Writes and reads comma-separated values as a spreadsheet does (RFC 4180): a cell with a comma, a quote or
/// a line break stands in quotes, and a quote in it is doubled. It writes commas, and reads semicolons or tabs too,
/// which a spreadsheet saves in the countries where the comma is the decimal mark.
/// </summary>
public static class Csv
{
    // A spreadsheet takes a cell that starts with one of these for a formula and runs it.
    private const string FormulaStarts = "=+-@\t\r";

    // What can stand between the cells of a file that is read, the comma first: it wins when two are as frequent.
    private const string Separators = ",;\t";

    /// <summary>
    /// Writes the rows, each ending with a line break.
    /// </summary>
    public static string Write(IEnumerable<IReadOnlyList<string>> rows)
    {
        var text = new StringBuilder();

        foreach (var row in rows)
        {
            text.AppendJoin(',', row.Select(Quote)).Append("\r\n");
        }

        return text.ToString();
    }

    /// <summary>
    /// Reads the rows, without the empty lines. A byte order mark at the start is no part of the first cell.
    /// The cells are apart by what the first line has most of: commas, semicolons or tabs.
    /// </summary>
    public static List<List<string>> Read(string text)
    {
        var separator = SeparatorOf(text);
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var isQuoted = false;

        for (var index = text.StartsWith('\uFEFF') ? 1 : 0; index < text.Length; index++)
        {
            var character = text[index];
            var next = index + 1 < text.Length ? text[index + 1] : '\0';

            // Inside quotes everything is the cell's own, a separator and a line break too; two quotes are one,
            // and a single one ends the quoted part.
            if (isQuoted)
            {
                if (character != '"')
                {
                    cell.Append(character);
                }
                else if (next == '"')
                {
                    cell.Append('"');
                    index++;
                }
                else
                {
                    isQuoted = false;
                }
            }
            else if (character == '"')
            {
                isQuoted = true;
            }
            else if (character == separator)
            {
                EndCell(row, cell);
            }
            else if (character is '\r' or '\n')
            {
                if (character == '\r' && next == '\n') index++;

                EndCell(row, cell);
                EndRow(rows, ref row);
            }
            else
            {
                cell.Append(character);
            }
        }

        // The last row need not end with a line break.
        EndCell(row, cell);
        EndRow(rows, ref row);

        return rows;
    }

    // Counted outside the quotes of the first line, the headings, where a name with a semicolon in it is unlikely.
    private static char SeparatorOf(string text)
    {
        var counts = new int[Separators.Length];
        var isQuoted = false;

        foreach (var character in text)
        {
            if (character == '"')
            {
                isQuoted = !isQuoted;
            }
            else if (!isQuoted)
            {
                if (character is '\r' or '\n') break;

                var found = Separators.IndexOf(character);

                if (found >= 0) counts[found]++;
            }
        }

        return Separators[Array.IndexOf(counts, counts.Max())];
    }

    private static string Quote(string cell)
    {
        var guarded = IsFormulaLike(cell) ? "'" + cell : cell;

        return guarded.AsSpan().IndexOfAny(",\"\r\n") >= 0 || guarded != guarded.Trim()
            ? "\"" + guarded.Replace("\"", "\"\"") + "\""
            : guarded;
    }

    // Written with an apostrophe before it, which a spreadsheet takes for "this is text", and read without it again.
    // A cell that had apostrophes of its own before such a start gets one more, so it comes back as it was.
    private static bool IsFormulaLike(string cell)
    {
        var start = cell.AsSpan().TrimStart('\'');

        return start.Length > 0 && FormulaStarts.Contains(start[0]);
    }

    private static void EndCell(List<string> row, StringBuilder cell)
    {
        var text = cell.ToString();
        cell.Clear();

        row.Add(text.StartsWith('\'') && IsFormulaLike(text) ? text[1..] : text);
    }

    private static void EndRow(List<List<string>> rows, ref List<string> row)
    {
        if (row.Exists(cell => cell.Length > 0)) rows.Add(row);

        row = [];
    }
}