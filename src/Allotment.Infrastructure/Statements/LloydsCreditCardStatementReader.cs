using System.Globalization;
using Allotment.Domain.Records;

namespace Allotment.Infrastructure.Statements;

/// <summary>
/// Reads Lloyds Bank's export of a credit card's transactions as CSV: a line of headings, then a row for each
/// transaction, the newest first, with the day of the purchase and the day it cleared as 31/01/2027 and one
/// amount, what was spent above zero and what was paid to the card below it. The amount is turned round, so
/// money out of the card is below zero as in every statement, and a row's day is the day of the purchase. The
/// file has no balance and no number of the card. The bank's type is not read: most rows have "Not Available",
/// and a type that the bank filled in later would make a row that was read before a new one.
/// </summary>
public sealed class LloydsCreditCardStatementReader : IStatementReader
{
    private const string DateColumn = "Transaction Date";
    private const string ClearedColumn = "Transaction Cleared Date";
    private const string DescriptionColumn = "Transaction Description";
    private const string AmountColumn = "Transaction Amount";

    private const string DateFormat = "dd/MM/yyyy";

    // What a file must name in its first line to be this export. The day a row cleared is not read, and is
    // asked for because no other file of the bank has it.
    private static readonly string[] _required = [DateColumn, ClearedColumn, DescriptionColumn, AmountColumn];

    public string Name => "Lloyds Bank";

    public string Export => "Export of a credit card's transactions, as CSV";

    public bool Reads(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return StatementCells.Headings(text) is { } headings && StatementCells.Has(headings, _required);
    }

    public Statement Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var lines = Csv.Read(text);

        if (lines.Count == 0 || !StatementCells.Has(lines[0], _required))
        {
            throw new FormatException($"The file is not {Name}'s {Export}: its first line does not name the columns {string.Join(", ", _required)}.");
        }

        var headings = lines[0];
        var dateAt = StatementCells.IndexOf(headings, DateColumn);
        var descriptionAt = StatementCells.IndexOf(headings, DescriptionColumn);
        var amountAt = StatementCells.IndexOf(headings, AmountColumn);

        var rows = new List<StatementRow>();

        for (var index = 1; index < lines.Count; index++)
        {
            var line = lines[index];
            var rowNumber = index + 1;

            if (!DateOnly.TryParseExact(StatementCells.Cell(line, dateAt), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                throw new FormatException($"Row {rowNumber} of the statement has the date '{StatementCells.Cell(line, dateAt)}', which is not a day as 31/01/2027.");
            }

            var amountText = StatementCells.Cell(line, amountAt);

            if (!decimal.TryParse(amountText, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var spent))
            {
                throw new FormatException($"Row {rowNumber} of the statement has '{amountText}' as its {AmountColumn}, which is not an amount as 12.50.");
            }

            rows.Add(new StatementRow(date, null, StatementCells.Cell(line, descriptionAt), -spent, null));
        }

        StatementCells.PutOldestFirst(rows);

        // The file names neither the card nor a currency: the account it is read into has both.
        return new Statement(Name, null, null, rows);
    }
}