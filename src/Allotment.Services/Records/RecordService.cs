namespace Allotment.Services;

/// <summary>
/// Creates, changes and deletes the records typed by hand in the accounts of the pools the signed-in user has
/// access to, gives a record its note, and says what a record is (D44). A record is changed by the owner and
/// the editors of its account's pool. The records are read by <see cref="RecordQueries"/>.
/// </summary>
public class RecordService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider)
{
    /// <summary>
    /// Creates a record typed by hand in an account. Money in is the pool's income until something else is
    /// said, and money out is not explained yet. Returns null when the account is gone or not the user's to change.
    /// </summary>
    public async Task<Record?> CreateAsync(int accountId, RecordInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var description = RequiredText.Trim(input.Description, Record.DescriptionMaxLength, "description");
        var note = NoteOf(input.Note);
        var userId = currentUser.GetIdForCreating();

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
            Explanation = RecordExplaining.StartsAs(amount),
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

        if (currentUser.GetIdForWriting() is not { } userId) return;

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
            record.Explanation = RecordExplaining.StartsAs(amount);
        }

        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);
    }

    /// <summary>
    /// Gives a record its note, or takes it away with <c>null</c> or an empty one. A record that is gone or
    /// not the user's to change is left alone.
    /// </summary>
    public Task SetNoteAsync(int recordId, string? note, CancellationToken token = default) => SetNotesAsync([recordId], note, token);

    /// <summary>
    /// Gives several records the same note, in the place of the one each had, or takes their notes away with
    /// <c>null</c> or an empty one. A record that is gone or not the user's to change is left alone.
    /// </summary>
    public async Task SetNotesAsync(IReadOnlyCollection<int> recordIds, string? note, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(recordIds);

        var trimmedNote = NoteOf(note);

        if (currentUser.GetIdForWriting() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var records = await context.Records.EditableBy(userId).Where(record => recordIds.Contains(record.Id)).ToListAsync(token);

        if (records.Count == 0) return;

        foreach (var record in records)
        {
            record.Note = trimmedNote;
        }

        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);
    }

    /// <summary>
    /// Says what records are, all in the same way (D44): they pay a planned line of their pool or are one,
    /// they are given to plots by parts, they are the pool's income, they are a transfer between the user's
    /// own accounts, or, with <see cref="RecordExplanation.None"/>, nothing is said of them any more. A
    /// record the explanation does not fit is left as it is: money out is no income, and a commitment is not
    /// the line of money in. Nothing is changed when a plot is not the user's to change, and a record that
    /// is gone or not the user's to change is left alone.
    /// </summary>
    public async Task ExplainAsync(IReadOnlyCollection<int> recordIds, ExplanationInput said, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(recordIds);
        ArgumentNullException.ThrowIfNull(said);
        said.Check();

        if (currentUser.GetIdForWriting() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var records = await context.Records
            .EditableBy(userId)
            .Where(record => recordIds.Contains(record.Id))
            .Include(record => record.Account)
            .Include(record => record.Shares)
            .ToListAsync(token);

        var line = said.PlannedLineId is { } lineId
            ? await context.PlannedLines.AsNoTracking().EditableBy(userId).SingleOrDefaultAsync(line => line.Id == lineId, token)
            : null;

        if (said.Explanation == RecordExplanation.Line && line is null) return;

        var plotIds = said.Shares.Select(share => share.PlotId).ToList();
        var editablePlots = await context.Plots.EditableBy(userId).CountAsync(plot => plotIds.Contains(plot.Id), token);

        if (editablePlots != plotIds.Count) return;

        var fitting = records
            .Where(record => RecordExplaining.Fits(said.Explanation, record.Amount, line?.Kind) && (line is null || line.PoolId == record.Account?.PoolId))
            .ToList();

        if (fitting.Count == 0) return;

        foreach (var record in fitting)
        {
            Set(record, said.Explanation, line?.Id, said.Shares);
        }

        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);
    }

    /// <summary>
    /// Says of each record the planned line it pays or is, by the record's id: the offers of
    /// <see cref="RecordQueries.GetLineOffersAsync"/> that the user accepted, in one go. A record and a line that are not
    /// of one pool, or do not go the same way, are left alone, and so is what is not the user's to change.
    /// </summary>
    public async Task ExplainByLinesAsync(IReadOnlyDictionary<int, int> lineOfRecord, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(lineOfRecord);

        if (currentUser.GetIdForWriting() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var recordIds = lineOfRecord.Keys.ToList();
        var lineIds = lineOfRecord.Values.Distinct().ToList();

        var records = await context.Records
            .EditableBy(userId)
            .Where(record => recordIds.Contains(record.Id))
            .Include(record => record.Account)
            .Include(record => record.Shares)
            .ToListAsync(token);

        var lines = await context.PlannedLines.AsNoTracking().EditableBy(userId).Where(line => lineIds.Contains(line.Id)).ToDictionaryAsync(line => line.Id, token);
        var explained = 0;

        foreach (var record in records)
        {
            if (!lines.TryGetValue(lineOfRecord[record.Id], out var line)) continue;

            if (line.PoolId != record.Account?.PoolId || !RecordExplaining.Fits(RecordExplanation.Line, record.Amount, line.Kind)) continue;

            Set(record, RecordExplanation.Line, line.Id, []);
            explained++;
        }

        if (explained == 0) return;

        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);
    }

    /// <summary>
    /// Deletes a record with its shares. One that is gone or not the user's to change is left alone.
    /// </summary>
    public async Task DeleteAsync(int recordId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var deleted = await context.Records.EditableBy(userId).Where(record => record.Id == recordId).ExecuteDeleteAsync(token);

        if (deleted == 0) return;

        changes.Notify(DataChange.Records);
    }

    // What is said of a record is put in the place of what was said before: the line, and the shares, of
    // which those that stay keep their rows.
    private static void Set(Record record, RecordExplanation explanation, int? lineId, IReadOnlyList<RecordShareInput> shares)
    {
        record.Explanation = explanation == RecordExplanation.None ? RecordExplaining.StartsAs(record.Amount) : explanation;
        record.PlannedLineId = lineId;

        record.Shares.RemoveAll(share => !shares.Any(wanted => wanted.PlotId == share.PlotId));

        foreach (var wanted in shares)
        {
            if (record.Shares.Find(share => share.PlotId == wanted.PlotId) is { } share)
            {
                share.Parts = wanted.Parts;
            }
            else
            {
                record.Shares.Add(new RecordShare { PlotId = wanted.PlotId, Parts = wanted.Parts });
            }
        }
    }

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