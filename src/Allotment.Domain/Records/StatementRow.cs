using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Allotment.Domain.Records;

/// <summary>
/// One row of a bank's statement as a reader gave it: the day, the bank's own type where it has one, its
/// description, the amount, above zero for money in and below it for money out, and the balance after the row
/// where the statement has one. The currency is the account's.
/// </summary>
public sealed record StatementRow(DateOnly Date, string? BankType, string Description, decimal Amount, decimal? Balance)
{
    // Stands between the columns in what is hashed, so "AB" beside "C" is not what "A" beside "BC" is.
    private const char Separator = '\u001F';

    // An amount with no zeros at its end, so 0.5 and 0.50 are one amount.
    private const string AmountFormat = "0.####";

    /// <summary>
    /// What says that a row was read before (D42): a hash of its columns, as 64 hexadecimal digits. Rows that
    /// are alike in every column have the same key, and one statement can hold several of them.
    /// </summary>
    public string Key
    {
        get
        {
            var columns = string.Join(Separator,
                Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                BankType,
                Description,
                Amount.ToString(AmountFormat, CultureInfo.InvariantCulture),
                Balance?.ToString(AmountFormat, CultureInfo.InvariantCulture));

            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(columns)));
        }
    }
}