namespace Allotment.Services;

/// <summary>
/// Creates, changes and deletes the records typed by hand in the accounts of the pools the signed-in user has
/// access to, and gives a record its note. A record is changed by the owner and the editors of its account's
/// pool, and every change says how it ended (D53). The records are read by <see cref="RecordQueries"/>, and
/// what a record is, is said by <see cref="ExplainingService"/>.
/// </summary>
public class RecordService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider)
{
    private const string BankSaidIt = "What a statement said is the bank's: a record read from one takes only a note.";

    /// <summary>
    /// Creates a record typed by hand in an account, and says its id. Money in is the pool's income until
    /// something else is said, and money out is not explained. What cannot be a record is refused with the
    /// sentence of <see cref="RecordInput.Refusal"/>, and an account that is gone or not the user's to
    /// change takes none. It is added under the lock the account's currency is changed under, so the record
    /// is an amount in the currency the account keeps (D55).
    /// </summary>
    public async Task<ChangeResult> CreateAsync(int accountId, RecordInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        var account = await context.LockedBankAccount(accountId).AsNoTracking().EditableBy(userId).SingleOrDefaultAsync(token);

        if (account is null) return ChangeResult.Gone;

        if (input.Refusal(account.Currency) is { } refusal) return ChangeResult.Refused(refusal);

        var amount = Currencies.Round(input.Amount, account.Currency);

        var record = new Record
        {
            BankAccountId = accountId,
            Date = input.Date,
            Description = input.Description.Trim(),
            Amount = amount,
            Note = RecordNotes.Of(input.Note),
            Explanation = RecordExplaining.StartsAs(amount),
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        context.Records.Add(record);
        await context.SaveChangesAsync(token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Records, account.PoolId);

        return ChangeResult.Made(record.Id);
    }

    /// <summary>
    /// Changes a record typed by hand: its day, its description, its amount and its note. What a statement
    /// said is the bank's, so a record read from one is refused here and takes only a note, through
    /// <see cref="SetNoteAsync"/>. A record whose amount turns from out to in, or the other way round, starts
    /// again where what was said of it no longer fits (D67). It is changed under the lock a statement is
    /// read under, so a reading that takes the record sees it either before the change or after (D55).
    /// </summary>
    public async Task<ChangeResult> UpdateAsync(int recordId, RecordInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (await PlaceOfAsync(context, userId, recordId, token) is not { } place) return ChangeResult.Gone;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        var currency = await context.LockedBankAccount(place.BankAccountId).Select(account => account.Currency).SingleOrDefaultAsync(token);
        var record = await context.Records.SingleOrDefaultAsync(record => record.Id == recordId && record.BankAccountId == place.BankAccountId, token);

        if (currency is null || record is null) return ChangeResult.Gone;

        if (record.RowKey is not null) return ChangeResult.Refused(BankSaidIt);

        if (input.Refusal(currency) is { } refusal) return ChangeResult.Refused(refusal);

        var description = input.Description.Trim();
        var amount = Currencies.Round(input.Amount, currency);
        var note = RecordNotes.Of(input.Note);

        if (record.Date == input.Date && record.Description == description && record.Amount == amount && record.Note == note) return ChangeResult.Unchanged;

        var hasTurned = amount > 0 != record.Amount > 0;

        record.Date = input.Date;
        record.Description = description;
        record.Amount = amount;
        record.Note = note;

        // Money out that became money in, or the other way round, is no longer the income it was, and its
        // line is of the other kind: it starts again. Plots and a transfer take both ways, and stay.
        if (hasTurned && record.Explanation is RecordExplanation.None or RecordExplanation.Income or RecordExplanation.Line)
        {
            record.Explanation = RecordExplaining.StartsAs(amount);
            record.PlannedLineId = null;
        }

        await context.SaveChangesAsync(token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Records, place.PoolIds);

        return ChangeResult.Stored;
    }

    /// <summary>
    /// Gives a record its note, or takes it away with <c>null</c> or an empty one.
    /// </summary>
    public Task<ChangeResult> SetNoteAsync(int recordId, string? note, CancellationToken token = default) => SetNotesAsync([recordId], note, token);

    /// <summary>
    /// Gives several records the same note, in the place of the one each had, or takes their notes away with
    /// <c>null</c> or an empty one. A record that has the note already is not written, and one that is gone
    /// or not the user's to change is left and counted. A record a part of which is given to a plot the user
    /// may not change takes a note all the same: only how it is divided is not the user's (D66).
    /// </summary>
    public async Task<ChangeResult> SetNotesAsync(IReadOnlyCollection<int> recordIds, string? note, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(recordIds);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (RecordNotes.Refusal(note) is { } refusal) return ChangeResult.Refused(refusal);

        var trimmedNote = RecordNotes.Of(note);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var records = await context.Records.EditableBy(userId).Where(record => recordIds.Contains(record.Id)).Include(record => record.BankAccount).ToListAsync(token);
        var left = recordIds.Distinct().Count() - records.Count;
        var noted = records.Where(record => record.Note != trimmedNote).ToList();

        if (noted.Count == 0) return ChangeResult.Of(0, left);

        foreach (var record in noted)
        {
            record.Note = trimmedNote;
        }

        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records, noted.Select(record => record.BankAccount!.PoolId));

        return ChangeResult.Of(noted.Count, left);
    }

    /// <summary>
    /// Deletes a record with its shares, under the lock a statement is read under: a reading that takes a
    /// typed record does not find it gone when it stores (D55).
    /// </summary>
    public async Task<ChangeResult> DeleteAsync(int recordId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (await PlaceOfAsync(context, userId, recordId, token) is not { } place) return ChangeResult.Gone;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        await context.LockedBankAccount(place.BankAccountId).Select(account => account.Id).ToListAsync(token);
        var deleted = await context.Records.Where(record => record.Id == recordId && record.BankAccountId == place.BankAccountId).ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        if (deleted == 0) return ChangeResult.Gone;

        changes.Notify(DataChange.Records, place.PoolIds);

        return ChangeResult.Stored;
    }

    // Where a record the user may change is: its account, whose row is locked next, and the pools a change
    // of it touches, its account's and those of the plots it is given to.
    private static async Task<Place?> PlaceOfAsync(AllotmentDbContext context, int userId, int recordId, CancellationToken token)
    {
        var found = await context.Records.AsNoTracking()
            .EditableBy(userId)
            .Where(record => record.Id == recordId)
            .Select(record => new { record.BankAccountId, record.BankAccount!.PoolId, PlotPoolIds = record.Shares.Select(share => share.Plot!.PoolId).ToList() })
            .SingleOrDefaultAsync(token);

        return found is null ? null : new Place(found.BankAccountId, [found.PoolId, .. found.PlotPoolIds]);
    }

    private sealed record Place(int BankAccountId, int[] PoolIds);
}