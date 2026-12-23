using System.Globalization;
using Allotment.Domain.Records;
using Allotment.Infrastructure.Statements;

namespace Allotment.Services;

/// <summary>
/// Reads a bank's statement file into an account of a pool the signed-in user may change, says first what
/// that would add, and takes an import back. The file is bytes in memory for as long as a call lasts and is
/// not kept: only its rows are (D48).
/// </summary>
public class StatementImportService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider, StatementReaders readers)
{
    /// <summary>
    /// The largest file that is read, 5 MB (Q25 of the M2 plan).
    /// </summary>
    public const int MaxFileBytes = 5 * 1024 * 1024;

    /// <summary>
    /// The most rows a file may have.
    /// </summary>
    public const int MaxRows = 20_000;

    /// <summary>
    /// The files that are read, each as the bank's name with what the bank calls the file.
    /// </summary>
    public IReadOnlyList<string> ReadFiles => readers.Known;

    /// <summary>
    /// Returns the imports of an account the user has access to, the newest first, each with the number of
    /// records it still has.
    /// </summary>
    public async Task<List<ImportStanding>> GetAccountImportsAsync(int accountId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var imports = await context.StatementImports.AsNoTracking()
            .VisibleTo(userId)
            .Where(import => import.AccountId == accountId)
            .OrderByDescending(import => import.ImportedAt)
            .ThenByDescending(import => import.Id)
            .Select(import => new { Import = import, Records = import.Records.Count })
            .ToListAsync(token);

        return [.. imports.Select(row => new ImportStanding(row.Import, row.Records))];
    }

    /// <summary>
    /// Says what reading the file into the account would do, and stores nothing. Returns null when the account
    /// is gone or not the user's to change, and throws <see cref="StatementRefusedException"/> when the file
    /// is not read: no reader knows it, a row cannot be read, it is another account's, or it is too large.
    /// </summary>
    public async Task<StatementPreview?> GetPreviewAsync(int accountId, byte[] file, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var account = await context.Accounts.AsNoTracking().EditableBy(userId).SingleOrDefaultAsync(account => account.Id == accountId, token);

        if (account is null) return null;

        var reading = await ReadAsync(context, account, file, token);
        var rows = reading.Statement.Rows;

        return new StatementPreview(
            reading.Statement.Reader,
            rows.Count,
            rows.Count > 0 ? rows[0].Date : null,
            rows.Count > 0 ? rows[^1].Date : null,
            reading.NewRows,
            reading.TypedIds.Count(id => id is not null),
            reading.HoldsNow,
            reading.HoldsAfter,
            reading.Stated is not null);
    }

    /// <summary>
    /// Reads the file into the account: every row the account does not have yet becomes a record, the oldest
    /// first, money in as the pool's income and money out not explained. A row that the user typed in by
    /// hand already is not added twice: the typed record takes the bank's words, and what was typed stays as
    /// its note. Where the statement says what the account held after its last row, the account holds that.
    /// Returns the import, or null when nothing in the file is new or the account is gone or not the user's
    /// to change, and throws <see cref="StatementRefusedException"/> when the file is not read.
    /// </summary>
    public async Task<StatementImport?> CreateAsync(int accountId, byte[] file, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var userId = await currentUser.GetIdForCreatingAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var account = await context.Accounts.EditableBy(userId).SingleOrDefaultAsync(account => account.Id == accountId, token);

        if (account is null) return null;

        var reading = await ReadAsync(context, account, file, token);

        if (reading.NewRows.Count == 0) return null;

        var rows = reading.Statement.Rows;
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var import = new StatementImport
        {
            AccountId = accountId,
            UserId = userId,
            Reader = reading.Statement.Reader,
            RowsRead = rows.Count,
            RowsNew = reading.NewRows.Count,
            FirstDate = rows[0].Date,
            LastDate = rows[^1].Date,
            ImportedAt = now
        };

        var typedIds = reading.TypedIds.OfType<int>().ToList();
        var typed = await context.Records.Where(record => record.AccountId == accountId && typedIds.Contains(record.Id)).ToDictionaryAsync(record => record.Id, token);

        for (var index = 0; index < reading.NewRows.Count; index++)
        {
            var row = reading.NewRows[index];

            if (reading.TypedIds[index] is { } typedId && typed.TryGetValue(typedId, out var record))
            {
                record.Note = NoteOfTyped(record, row);
                record.Date = row.Date;
                record.Description = Cut(row.Description, Record.DescriptionMaxLength);
                record.Import = import;
            }
            else
            {
                record = new Record
                {
                    AccountId = accountId,
                    Date = row.Date,
                    Description = Cut(row.Description, Record.DescriptionMaxLength),
                    Amount = row.Amount,
                    Explanation = RecordExplaining.StartsAs(row.Amount),
                    CreatedAt = now
                };

                import.Records.Add(record);
            }

            record.BankType = row.BankType is null ? null : Cut(row.BankType, Record.BankTypeMaxLength);
            record.Balance = row.Balance;
            record.RowKey = row.Key;
        }

        // D45: the pool's rules explain what they find among the new rows, and a typed record nobody explained.
        await RecordRuleService.ExplainAsync(context, account.PoolId, [.. import.Records, .. typed.Values], token);

        // D39: the digits a statement shows are the account's where nobody gave them.
        account.NumberEnd ??= reading.Statement.AccountNumberEnd;

        if (reading.Stated is { } stated)
        {
            account.StatedBalance = stated.Balance;
            account.StatedOn = stated.On;
        }

        context.StatementImports.Add(import);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);

        return import;
    }

    /// <summary>
    /// Takes an import back: deletes it with the records it still has, those typed by hand that took one of
    /// its rows among them. One that is gone or not the user's to change is left alone.
    /// </summary>
    public async Task DeleteAsync(int importId, CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.StatementImports.EditableBy(userId).AnyAsync(import => import.Id == importId, token)) return;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        // The records first: they do not go with their import in the database.
        await context.Records.Where(record => record.ImportId == importId).ExecuteDeleteAsync(token);
        await context.StatementImports.Where(import => import.Id == importId).ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Records);
    }

    // What the file is and what it would do to the account, worked out from the account's records as they are.
    private async Task<Reading> ReadAsync(AllotmentDbContext context, Account account, byte[] file, CancellationToken token)
    {
        var statement = StatementOf(file);

        if (statement.AccountNumberEnd is { } fileEnd && account.NumberEnd is { } accountEnd && fileEnd != accountEnd)
        {
            throw new StatementRefusedException($"This file is of an account whose number ends in {fileEnd}, and \"{account.Name}\" ends in {accountEnd}. Read it into its own account, or change the digits of this one if they are wrong.");
        }

        if (statement.Currency is { } currency && currency != account.Currency)
        {
            throw new StatementRefusedException($"The file's amounts are in {currency}, and \"{account.Name}\" keeps {account.Currency}. Read it into an account in {currency}.");
        }

        var held = await context.Records.AsNoTracking()
            .Where(record => record.AccountId == account.Id)
            .Select(record => new HeldRecord(record.Id, record.Date, record.Amount, record.RowKey))
            .ToListAsync(token);

        var heldKeys = held.Where(record => record.RowKey is not null).GroupBy(record => record.RowKey!).ToDictionary(group => group.Key, group => group.Count());
        var newRows = StatementRows.NewAmong(statement.Rows, heldKeys);
        var typedIds = StatementRows.TypedAmong(newRows, held.Where(record => record.RowKey is null).Select(record => new TypedRecord(record.Id, record.Date, record.Amount)));

        // A statement that says what the account held after its last row says so for that day, unless the
        // account's balance was said for a later one.
        var stated = statement.Rows.Count > 0 && statement.Rows[^1] is { Balance: { } balance, Date: var lastDay } && lastDay >= account.StatedOn
            ? new StatedBalance(balance, lastDay)
            : null;

        // The records as they will be: a typed one that takes a row moves to the row's day, and the other new rows are added.
        var takenRows = new Dictionary<int, StatementRow>();
        var added = new List<StatementRow>();

        for (var index = 0; index < newRows.Count; index++)
        {
            if (typedIds[index] is { } typedId)
            {
                takenRows[typedId] = newRows[index];
            }
            else
            {
                added.Add(newRows[index]);
            }
        }

        var after = stated ?? new StatedBalance(account.StatedBalance, account.StatedOn);

        var holdsNow = account.StatedBalance + held.Where(record => record.Date > account.StatedOn).Sum(record => record.Amount);

        var holdsAfter = after.Balance
            + held.Where(record => (takenRows.TryGetValue(record.Id, out var row) ? row.Date : record.Date) > after.On).Sum(record => record.Amount)
            + added.Where(row => row.Date > after.On).Sum(row => row.Amount);

        return new Reading(statement, newRows, typedIds, stated, holdsNow, holdsAfter);
    }

    // The statement in the file, or the refusal that says why it is not read.
    private Statement StatementOf(byte[] file)
    {
        if (file.Length > MaxFileBytes)
        {
            throw new StatementRefusedException($"The file is larger than {MaxFileBytes / (1024 * 1024)} MB. Export a shorter time from the bank, a year at most, and read it in parts.");
        }

        Statement statement;

        try
        {
            statement = readers.Read(file);
        }
        catch (FormatException exception)
        {
            // What a reader says of a file it cannot read names the row, or the files that are read.
            throw new StatementRefusedException(exception.Message, exception);
        }

        if (statement.Rows.Count > MaxRows)
        {
            throw new StatementRefusedException(string.Create(CultureInfo.InvariantCulture, $"The file has {statement.Rows.Count:N0} rows, and at most {MaxRows:N0} are read at once. Export a shorter time from the bank and read it in parts."));
        }

        return statement;
    }

    // What the user typed stays as the note, before a note the record had, when the bank's words take its place.
    private static string? NoteOfTyped(Record typed, StatementRow row)
    {
        if (string.Equals(typed.Description, row.Description, StringComparison.OrdinalIgnoreCase)) return typed.Note;

        return Cut(typed.Note is null ? typed.Description : $"{typed.Description}: {typed.Note}", Record.NoteMaxLength);
    }

    private static string Cut(string text, int maxLength) => text.Length <= maxLength ? text : text[..maxLength];

    private sealed record HeldRecord(int Id, DateOnly Date, decimal Amount, string? RowKey);

    private sealed record StatedBalance(decimal Balance, DateOnly On);

    private sealed record Reading(Statement Statement, IReadOnlyList<StatementRow> NewRows, IReadOnlyList<int?> TypedIds, StatedBalance? Stated, decimal HoldsNow, decimal HoldsAfter);
}