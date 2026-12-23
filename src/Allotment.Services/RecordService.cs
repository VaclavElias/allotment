namespace Allotment.Services;

/// <summary>
/// Reads the records of the accounts of the pools the signed-in user has access to, and creates, changes and
/// deletes those typed by hand. A record is changed by the owner and the editors of its account's pool.
/// </summary>
public class RecordService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider)
{
    /// <summary>
    /// Returns the records of a month of every account of a pool the user has access to, the newest first,
    /// each with its account and the planned line it pays.
    /// </summary>
    public async Task<List<Record>> GetPoolRecordsAsync(int poolId, Month month, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();
        var firstDay = month.FirstDay;
        var nextMonth = month.AddMonths(1).FirstDay;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        return await context.Records.AsNoTracking()
            .VisibleTo(userId)
            .Where(record => record.Account!.PoolId == poolId && record.Date >= firstDay && record.Date < nextMonth)
            .Include(record => record.Account)
            .Include(record => record.Line)
            .OrderByDescending(record => record.Date)
            .ThenByDescending(record => record.Id)
            .ToListAsync(token);
    }

    /// <summary>
    /// Creates a record typed by hand in an account. Money in is the pool's income until something else is
    /// said, and money out is not explained yet. Returns null when the account is gone or not the user's to change.
    /// </summary>
    public async Task<Record?> CreateAsync(int accountId, RecordInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var description = RequiredText.Trim(input.Description, Record.DescriptionMaxLength, "description");
        var note = NoteOf(input.Note);
        var userId = await currentUser.GetIdForCreatingAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var account = await context.Accounts.AsNoTracking().EditableBy(userId).SingleOrDefaultAsync(account => account.Id == accountId, token);

        if (account is null) return null;

        var amount = AmountOf(input.Amount, account.Currency);

        var record = new Record
        {
            AccountId = accountId,
            Date = input.Date,
            Description = description,
            Amount = amount,
            Note = note,
            Explanation = WhenNothingIsSaid(amount),
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        context.Records.Add(record);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);

        return record;
    }

    /// <summary>
    /// Changes a record typed by hand: its day, its description, its amount and its note. What a statement
    /// said is the bank's, so a record read from one is left alone here and takes only a note, through
    /// <see cref="SetNoteAsync"/>. A record that is gone or not the user's to change is left alone too.
    /// </summary>
    public async Task UpdateAsync(int recordId, RecordInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var description = RequiredText.Trim(input.Description, Record.DescriptionMaxLength, "description");
        var note = NoteOf(input.Note);

        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var record = await context.Records.EditableBy(userId).Include(record => record.Account).SingleOrDefaultAsync(record => record.Id == recordId, token);

        if (record?.Account is null || record.RowKey is not null) return;

        var amount = AmountOf(input.Amount, record.Account.Currency);
        var hasTurned = amount > 0 != record.Amount > 0;

        record.Date = input.Date;
        record.Description = description;
        record.Amount = amount;
        record.Note = note;

        // Money out that became money in, or the other way round, starts again where nothing was said of it.
        if (hasTurned && record.Explanation is RecordExplanation.None or RecordExplanation.Income)
        {
            record.Explanation = WhenNothingIsSaid(amount);
        }

        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);
    }

    /// <summary>
    /// Gives a record its note, or takes it away with <c>null</c> or an empty one. A record that is gone or
    /// not the user's to change is left alone.
    /// </summary>
    public async Task SetNoteAsync(int recordId, string? note, CancellationToken token = default)
    {
        var trimmedNote = NoteOf(note);

        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var record = await context.Records.EditableBy(userId).SingleOrDefaultAsync(record => record.Id == recordId, token);

        if (record is null) return;

        record.Note = trimmedNote;
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);
    }

    /// <summary>
    /// Deletes a record with its shares. One that is gone or not the user's to change is left alone.
    /// </summary>
    public async Task DeleteAsync(int recordId, CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var deleted = await context.Records.EditableBy(userId).Where(record => record.Id == recordId).ExecuteDeleteAsync(token);

        if (deleted == 0) return;

        changes.Notify(DataChange.Records);
    }

    // Q21 of the M2 plan: money in is income until something else is said, and only money out waits to be explained.
    private static RecordExplanation WhenNothingIsSaid(decimal amount) => amount > 0 ? RecordExplanation.Income : RecordExplanation.None;

    // The amount rounded to the account's currency; a record of nothing is refused, also when rounding leaves nothing.
    private static decimal AmountOf(decimal amount, string currency)
    {
        var rounded = Currencies.Round(amount, currency);

        if (rounded == 0)
        {
            throw new ArgumentException("A record is money in or money out: its amount is not zero.", nameof(amount));
        }

        return rounded;
    }

    // A note trimmed, with an empty one as none.
    private static string? NoteOf(string? note)
    {
        var trimmed = note?.Trim();

        if (string.IsNullOrEmpty(trimmed)) return null;

        if (trimmed.Length > Record.NoteMaxLength)
        {
            throw new ArgumentException($"A note has at most {Record.NoteMaxLength} characters.", nameof(note));
        }

        return trimmed;
    }
}