using System.Globalization;
using Allotment.Core;

namespace Allotment.Infrastructure.Statements;

/// <summary>
/// Reads Slovenská sporiteľňa's export of an account's transactions as CSV: a line of headings in Slovak, then
/// a row for each transaction, the newest first, with the date as 31.01.2027, one amount with a comma as its
/// decimal mark and a minus before money out, and its currency. The file has no balance. The partner's name, the
/// transaction's description and the variable symbol make the row's description. No account number of a partner
/// is read, and of the account's own only the last four digits are kept (D48).
/// </summary>
public sealed class SlovenskaSporitelnaStatementReader : IStatementReader
{
    private const string AccountColumn = "Vlastný IBAN";
    private const string DateColumn = "Dátum splatnosti";
    private const string AmountColumn = "Suma";
    private const string CurrencyColumn = "Mena";
    private const string PartnerColumn = "Partner";
    private const string DescriptionColumn = "Popis transakcie";
    private const string TypeColumn = "Typ transakcie";
    private const string VariableSymbolColumn = "Variabilný symbol";

    private const string DateFormat = "d.M.yyyy";

    // What a file must name in its first line to be this export. The account's own number and the variable symbol
    // are read where the file has them, and the other columns the bank offers are not read at all.
    private static readonly string[] _required = [DateColumn, AmountColumn, CurrencyColumn, PartnerColumn, DescriptionColumn, TypeColumn];

    public string Name => "Slovenská sporiteľňa";

    public string Export => "Export of transactions, as CSV";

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
        var accountAt = StatementCells.IndexOf(headings, AccountColumn);
        var dateAt = StatementCells.IndexOf(headings, DateColumn);
        var amountAt = StatementCells.IndexOf(headings, AmountColumn);
        var currencyAt = StatementCells.IndexOf(headings, CurrencyColumn);
        var partnerAt = StatementCells.IndexOf(headings, PartnerColumn);
        var descriptionAt = StatementCells.IndexOf(headings, DescriptionColumn);
        var typeAt = StatementCells.IndexOf(headings, TypeColumn);
        var variableSymbolAt = StatementCells.IndexOf(headings, VariableSymbolColumn);

        var rows = new List<StatementRow>();
        string? account = null;
        string? currency = null;

        for (var index = 1; index < lines.Count; index++)
        {
            // A row of a file with no quotes is put together again first.
            var line = Mended(lines[index], headings.Count, amountAt);
            var rowNumber = index + 1;

            if (line.Count > headings.Count)
            {
                throw new FormatException($"Row {rowNumber} of the statement has more values than the file has headings: a value with a comma in it must stand in quotes. Choose double quotes in the bank's export (Úvodzovky: Dvojité úvodzovky).");
            }

            // A row that cannot be read stops the whole file and says its number: a file is never read in part.
            if (!DateOnly.TryParseExact(StatementCells.Cell(line, dateAt), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                throw new FormatException($"Row {rowNumber} of the statement has the date '{StatementCells.Cell(line, dateAt)}', which is not a day as 31.01.2027.");
            }

            var amount = Amount(StatementCells.Cell(line, amountAt), rowNumber);
            var rowAccount = WithoutSpaces(StatementCells.Cell(line, accountAt));

            // The account is the first one a row names, and every row must be of it.
            if (rowAccount.Length > 0)
            {
                account ??= rowAccount;

                if (account != rowAccount)
                {
                    throw new FormatException($"Row {rowNumber} of the statement is of another account than the rows before it. Export one account at a time.");
                }
            }

            var rowCurrency = StatementCells.Cell(line, currencyAt).ToUpperInvariant();

            // So with the currency, which the statement says for the account it is read into.
            if (rowCurrency.Length > 0)
            {
                currency ??= rowCurrency;

                if (currency != rowCurrency)
                {
                    throw new FormatException($"Row {rowNumber} of the statement is in {rowCurrency} and the rows before it are in {currency}. Export one currency at a time.");
                }
            }

            // A row of nothing, as a charge that a discount took away, is no money in and none out.
            if (amount == 0) continue;

            var type = StatementCells.Cell(line, typeAt);
            var description = Description(
                StatementCells.Cell(line, partnerAt),
                StatementCells.Cell(line, descriptionAt),
                type,
                StatementCells.Cell(line, variableSymbolAt));

            rows.Add(new StatementRow(date, type.Length > 0 ? type : null, description, amount, null));
        }

        // The bank writes the newest row first; the rows are handed on oldest first.
        StatementCells.PutOldestFirst(rows);

        return new Statement(Name, StatementCells.LastFourDigits(account), currency, rows);
    }

    // The bank's export has quotes around its values only where the user chooses them. A file with none has
    // a comma inside a value as well as between two values: the
    // decimal mark of the amount, and a comma in a name. The one in a name is followed by a space, and the
    // amount's by its two digits, under the amount's heading, so such a row is put together again. A row of
    // a file that has its quotes has as many values as headings and is left as it is.
    private static List<string> Mended(List<string> line, int headingCount, int amountAt)
    {
        if (line.Count <= headingCount) return line;

        var cells = new List<string>(line.Count);

        foreach (var cell in line)
        {
            if (cells.Count > 0 && cell.StartsWith(' '))
            {
                cells[^1] += "," + cell;
            }
            else
            {
                cells.Add(cell);
            }
        }

        if (cells.Count == headingCount + 1 && cells[amountAt + 1] is { Length: 2 } cents && cents.All(char.IsAsciiDigit))
        {
            cells[amountAt] += "," + cents;
            cells.RemoveAt(amountAt + 1);
        }

        return cells;
    }

    // The comma is the decimal mark, and a space between the thousands, also one that does not break, is left out.
    private static decimal Amount(string text, int rowNumber)
    {
        if (!decimal.TryParse(WithoutSpaces(text).Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
        {
            throw new FormatException($"Row {rowNumber} of the statement has '{text}' as its {AmountColumn}, which is not an amount as -12,50.");
        }

        return amount;
    }

    // The partner says who, the bank's description what, and the variable symbol which bill. A row with neither
    // a partner nor a description, as a charge of the bank's own, is named by its type.
    private static string Description(string partner, string description, string type, string variableSymbol)
    {
        List<string> parts = [.. new[] { partner, description }.Where(part => part.Length > 0)];

        if (parts.Count == 0 && type.Length > 0)
        {
            parts.Add(type);
        }

        if (variableSymbol.Length > 0)
        {
            parts.Add($"VS {variableSymbol}");
        }

        return string.Join(" - ", parts);
    }

    private static string WithoutSpaces(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));
}