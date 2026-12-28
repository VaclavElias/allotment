using System.Globalization;
using Allotment.Core;

namespace Allotment.Infrastructure.Statements;

/// <summary>
/// Reads Lloyds Bank's export of an account's transactions as CSV: a line of headings, then a row for each
/// transaction, the newest first, with the date as 31/01/2027, what went out and what came in in two columns
/// with no sign, and the balance after the row. The sort code is not read, and of the account number only the
/// last four digits are kept (D48).
/// </summary>
public sealed class LloydsStatementReader : IStatementReader
{
    private const string DateColumn = "Transaction Date";
    private const string TypeColumn = "Transaction Type";
    private const string AccountColumn = "Account Number";
    private const string DescriptionColumn = "Transaction Description";
    private const string DebitColumn = "Debit Amount";
    private const string CreditColumn = "Credit Amount";
    private const string BalanceColumn = "Balance";

    private const string DateFormat = "dd/MM/yyyy";

    // What a file must name in its first line to be this export. The bank's other file, of "midata", has the
    // amount in one column and hides parts of the descriptions, and is not read.
    private static readonly string[] _required = [DateColumn, TypeColumn, DescriptionColumn, DebitColumn, CreditColumn, BalanceColumn];

    public string Name => "Lloyds Bank";

    public string Export => "Export transactions, as CSV";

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

        // The columns are found by their headings, so their order in the file does not matter.
        var headings = lines[0];
        var dateAt = StatementCells.IndexOf(headings, DateColumn);
        var typeAt = StatementCells.IndexOf(headings, TypeColumn);
        var accountAt = StatementCells.IndexOf(headings, AccountColumn);
        var descriptionAt = StatementCells.IndexOf(headings, DescriptionColumn);
        var debitAt = StatementCells.IndexOf(headings, DebitColumn);
        var creditAt = StatementCells.IndexOf(headings, CreditColumn);
        var balanceAt = StatementCells.IndexOf(headings, BalanceColumn);

        var rows = new List<StatementRow>();
        string? account = null;

        for (var index = 1; index < lines.Count; index++)
        {
            var line = lines[index];
            var rowNumber = index + 1;

            // A row that cannot be read stops the whole file and says its number: a file is never read in part.
            if (!DateOnly.TryParseExact(StatementCells.Cell(line, dateAt), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                throw new FormatException($"Row {rowNumber} of the statement has the date '{StatementCells.Cell(line, dateAt)}', which is not a day as 31/01/2027.");
            }

            // Money out is a debit and money in a credit, each in a column of its own.
            var debit = Amount(line, debitAt, DebitColumn, rowNumber);
            var credit = Amount(line, creditAt, CreditColumn, rowNumber);

            if (debit is null && credit is null)
            {
                throw new FormatException($"Row {rowNumber} of the statement has neither a debit nor a credit amount.");
            }

            // The account is the first one a row names, and every row must be of it.
            var rowAccount = StatementCells.Cell(line, accountAt);

            if (rowAccount.Length > 0)
            {
                account ??= rowAccount;

                if (account != rowAccount)
                {
                    throw new FormatException($"Row {rowNumber} of the statement is of another account than the rows before it. Export one account at a time.");
                }
            }

            var type = StatementCells.Cell(line, typeAt);

            rows.Add(new StatementRow(
                date,
                type.Length > 0 ? type : null,
                StatementCells.Cell(line, descriptionAt),
                (credit ?? 0) - (debit ?? 0),
                Amount(line, balanceAt, BalanceColumn, rowNumber)));
        }

        // The bank writes the newest row first; the rows are handed on oldest first.
        StatementCells.PutOldestFirst(rows);

        // The file names no currency: the account it is read into has it.
        return new Statement(Name, StatementCells.LastFourDigits(account), null, rows);
    }

    // An empty cell is no amount: the bank leaves the debit of money in and the credit of money out empty.
    private static decimal? Amount(List<string> line, int column, string name, int rowNumber)
    {
        var text = StatementCells.Cell(line, column);

        if (text.Length == 0) return null;

        if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
        {
            throw new FormatException($"Row {rowNumber} of the statement has '{text}' as its {name}, which is not an amount as 12.50.");
        }

        return amount;
    }
}