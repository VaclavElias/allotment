using System.Globalization;
using Allotment.Infrastructure.Statements;

namespace Allotment.Services;

/// <summary>
/// Reads a bank's statement file into an account of a pool the signed-in user may change, says first what
/// that would add, and takes an import back. The file is bytes in memory for as long as a call lasts and is
/// not kept: only its rows are (D48). What is stored is decided under the lock of the account's row, and
/// every change says how it ended (D53, D55).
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
    public IReadOnlyList<string> ReadFiles => readers.KnownFiles;

    /// <summary>
    /// Returns the imports of an account the user has access to, the newest first, each with the number of
    /// records it still has.
    /// </summary>
    public async Task<List<ImportSummary>> GetAccountImportsAsync(int accountId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        return await context.StatementImports.AsNoTracking()
            .VisibleTo(userId)
            .Where(import => import.BankAccountId == accountId)
            .OrderByDescending(import => import.ImportedAt)
            .ThenByDescending(import => import.Id)
            .Select(import => new ImportSummary(import.Id, import.Reader, import.RowsRead, import.RowsNew, import.FirstDate, import.LastDate, import.ImportedAt, import.Records.Count))
            .ToListAsync(token);
    }

    /// <summary>
    /// Says what reading the file into the account would do, and stores nothing: the answer is unchanged,
    /// with the preview. A file that is not read is refused with the sentence that says why: no reader knows
    /// it, a row cannot be read, it is another account's, or it is too large. An account that is gone or not
    /// the user's to change answers so.
    /// </summary>
    public async Task<StatementAnswer> GetPreviewAsync(int accountId, byte[] file, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var userId = currentUser.GetId();
        var (statement, unread) = StatementOf(file);

        if (statement is null) return new(ChangeResult.Refused(unread));

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var account = await context.BankAccounts.AsNoTracking().EditableBy(userId).SingleOrDefaultAsync(account => account.Id == accountId, token);

        if (account is null) return new(ChangeResult.Gone);

        if (RefusalFor(statement, account) is { } refusal) return new(ChangeResult.Refused(refusal));

        var reading = await ReadAsync(context, account, statement, token);

        return new(ChangeResult.Unchanged, reading.Preview);
    }

    /// <summary>
    /// Reads the file into the account: every row the account does not have yet becomes a record, the oldest
    /// first, money in as the pool's income and money out not explained. A row that the user typed in by
    /// hand already is not added twice: the typed record takes the bank's words, and what was typed stays as
    /// its note. Where the statement says what the account held after its last row, the account holds that.
    /// <para>
    /// The file is parsed first. Then the account's row is locked and everything the reading decides on is
    /// read again under the lock (D55): the account, how many of each row it has, the typed records the rows
    /// would take and the day of the balance. So two readings of one file leave its rows once, and two rows
    /// that are alike stay two. <paramref name="expected"/> is what the preview said: where storing would no
    /// longer do that, nothing is stored, and the answer is <see cref="ChangeOutcome.ChangedMeanwhile"/>
    /// with the new preview. A file with nothing new answers unchanged, and what is stored says the import's id.
    /// </para>
    /// </summary>
    public async Task<StatementAnswer> CreateAsync(int accountId, byte[] file, StatementPreview expected, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(expected);

        if (currentUser.GetIdForWriting() is not { } userId) return new(ChangeResult.ReadOnly);

        var (statement, unread) = StatementOf(file);

        if (statement is null) return new(ChangeResult.Refused(unread));

        await using var context = await contextFactory.CreateDbContextAsync(token);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        // The account's row is locked to the end, so two readings of one file come one after the other (D55).
        var account = await context.LockedBankAccount(accountId).EditableBy(userId).SingleOrDefaultAsync(token);

        if (account is null) return new(ChangeResult.Gone);

        if (RefusalFor(statement, account) is { } refusal) return new(ChangeResult.Refused(refusal));

        // What the file would do now, set beside what the preview said it would.
        var reading = await ReadAsync(context, account, statement, token);

        if (!reading.Preview.IsSameAs(expected)) return new(ChangeResult.ChangedMeanwhile, reading.Preview);

        if (reading.NewRows.Count == 0) return new(ChangeResult.Unchanged, reading.Preview);

        var rows = statement.Rows;
        var now = timeProvider.GetUtcNow().UtcDateTime;

        // The import says what was read and what was new, and holds the records it made.
        var import = new StatementImport
        {
            BankAccountId = accountId,
            UserId = userId,
            Reader = statement.Reader,
            RowsRead = rows.Count,
            RowsNew = reading.NewRows.Count,
            FirstDate = rows[0].Date,
            LastDate = rows[^1].Date,
            ImportedAt = now
        };

        // A row that is the payment a record typed by hand stands for takes that record, which keeps what was said of it.
        var typedIds = reading.TypedIds.OfType<int>().ToList();
        var typed = typedIds.Count == 0
            ? []
            : await context.Records.Where(record => record.BankAccountId == accountId && typedIds.Contains(record.Id)).ToDictionaryAsync(record => record.Id, token);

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
                // A row with no record yet makes one, which starts as its amount says.
                record = new Record
                {
                    BankAccountId = accountId,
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
        HashSet<int> touched = [account.PoolId];
        await RecordRules.ExplainAsync(context, account.PoolId, [.. import.Records, .. typed.Values], touched, token);

        // D39: the digits a statement shows are the account's where nobody gave them.
        account.NumberEnd ??= statement.AccountNumberEnd;

        // The balance the file states, with its day, is the account's from now on.
        if (reading.Stated is { } stated)
        {
            account.StatedBalance = stated.Balance;
            account.StatedOn = stated.On;
        }

        context.StatementImports.Add(import);
        await context.SaveChangesAsync(token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Records, touched);

        return new(ChangeResult.Made(import.Id), reading.Preview);
    }

    /// <summary>
    /// Takes an import back: deletes it with the records it still has, those typed by hand that took one of
    /// its rows among them, under the lock a statement is read under (D55).
    /// </summary>
    public async Task<ChangeResult> DeleteAsync(int importId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var place = await context.StatementImports.AsNoTracking()
            .EditableBy(userId)
            .Where(import => import.Id == importId)
            .Select(import => new { import.BankAccountId, import.BankAccount!.PoolId })
            .SingleOrDefaultAsync(token);

        if (place is null) return ChangeResult.Gone;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        await context.LockedBankAccount(place.BankAccountId).Select(account => account.Id).ToListAsync(token);

        // The pools of the plots its records are given to hear of it too.
        var plotPoolIds = await context.RecordShares.Where(share => share.Record!.ImportId == importId).Select(share => share.Plot!.PoolId).Distinct().ToListAsync(token);

        // The records first: they do not go with their import in the database.
        await context.Records.Where(record => record.ImportId == importId).ExecuteDeleteAsync(token);
        var deleted = await context.StatementImports.Where(import => import.Id == importId).ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        if (deleted == 0) return ChangeResult.Gone;

        changes.Notify(DataChange.Records, plotPoolIds.Prepend(place.PoolId));

        return ChangeResult.Stored;
    }

    // Why a statement that was read is not this account's, as a sentence, or null where it can be read into it.
    private static string? RefusalFor(Statement statement, BankAccount account)
    {
        if (statement.AccountNumberEnd is { } fileEnd && account.NumberEnd is { } accountEnd && fileEnd != accountEnd)
        {
            return $"This file is of an account whose number ends in {fileEnd}, and \"{account.Name}\" ends in {accountEnd}. Read it into its own account, or change the digits of this one if they are wrong.";
        }

        return statement.Currency is { } currency && currency != account.Currency
            ? $"The file's amounts are in {currency}, and \"{account.Name}\" keeps {account.Currency}. Read it into an account in {currency}."
            : null;
    }

    // What the statement would do to the account, worked out from the account's records as they are.
    private static async Task<Reading> ReadAsync(AllotmentDbContext context, BankAccount account, Statement statement, CancellationToken token)
    {
        var held = await context.Records.AsNoTracking()
            .Where(record => record.BankAccountId == account.Id)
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

        var rows = statement.Rows;
        var preview = new StatementPreview(statement.Reader, rows.Count, rows.Count > 0 ? rows[0].Date : null, rows.Count > 0 ? rows[^1].Date : null, newRows, typedIds, holdsNow, holdsAfter, stated is not null);

        return new Reading(preview, stated);
    }

    // The statement in the file, or the sentence that says why it is not read. No database is asked.
    private (Statement? Statement, string Unread) StatementOf(byte[] file)
    {
        if (file.Length > MaxFileBytes) return (null, $"The file is larger than {MaxFileBytes / (1024 * 1024)} MB. Export a shorter time from the bank, a year at most, and read it in parts.");

        try
        {
            var statement = readers.Read(file);

            return statement.Rows.Count > MaxRows
                ? (null, string.Create(CultureInfo.InvariantCulture, $"The file has {statement.Rows.Count:N0} rows, and at most {MaxRows:N0} are read at once. Export a shorter time from the bank and read it in parts."))
                : (statement, "");
        }
        catch (FormatException exception)
        {
            // What a reader says of a file it cannot read names the row, or the files that are read.
            return (null, exception.Message);
        }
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

    // What a statement would do to an account: what the user is shown of it, and the balance it says, where it says one.
    private sealed record Reading(StatementPreview Preview, StatedBalance? Stated)
    {
        internal IReadOnlyList<StatementRow> NewRows => Preview.NewRows;

        internal IReadOnlyList<int?> TypedIds => Preview.TypedIds;
    }
}