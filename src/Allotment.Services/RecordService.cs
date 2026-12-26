using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// Reads the records of the accounts of the pools the signed-in user has access to, creates, changes and
/// deletes those typed by hand, and says what a record is (D44). A record is changed by the owner and the
/// editors of its account's pool.
/// </summary>
public class RecordService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider)
{
    /// <summary>
    /// How many records of more than one month are given at once: the newest. A search finds the older ones,
    /// and of the unexplained the rest follow as these are explained.
    /// </summary>
    public const int MostShown = 200;

    /// <summary>
    /// Returns the records of a month of every account of a pool the user has access to, the newest first,
    /// each with its account, the planned line it pays and the shares the user sees, each with its plot and
    /// its <see cref="RecordShare.Amount"/>.
    /// </summary>
    public Task<List<Record>> GetPoolRecordsAsync(int poolId, Month month, CancellationToken token = default) =>
        GetPoolRecordsAsync(poolId, new RecordFilter { Month = month }, token);

    /// <summary>
    /// Returns the records of a pool's accounts that are not explained yet, of every month, the newest
    /// first and <see cref="MostShown"/> at most.
    /// </summary>
    public Task<List<Record>> GetPoolUnexplainedAsync(int poolId, CancellationToken token = default) =>
        GetPoolRecordsAsync(poolId, new RecordFilter { IsUnexplained = true }, token);

    /// <summary>
    /// Returns the records of the accounts of a pool the user has access to that a filter asks for, the
    /// newest first: those of one month, all of them, or of every month <see cref="MostShown"/> at most; the
    /// unexplained alone, money in alone or money out alone where it says so; and of these the ones its
    /// search finds, a plot it names being one the record is given to or one its commitment goes out of, and
    /// an account it names the record's own.
    /// Each comes with its
    /// account, the planned line it pays with the line's plots, and the shares the user sees, each with its
    /// plot and its <see cref="RecordShare.Amount"/>.
    /// </summary>
    public async Task<List<Record>> GetPoolRecordsAsync(int poolId, RecordFilter filter, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var visiblePoolIds = await context.Pools.VisibleTo(userId).Select(pool => pool.Id).ToListAsync(token);
        var wanted = context.Records.AsNoTracking().VisibleTo(userId).Where(record => record.Account!.PoolId == poolId);

        if (filter.Month is { } month)
        {
            var firstDay = month.FirstDay;
            var nextMonth = month.AddMonths(1).FirstDay;

            wanted = wanted.Where(record => record.Date >= firstDay && record.Date < nextMonth);
        }

        if (filter.IsUnexplained)
        {
            wanted = wanted.Where(record => record.Explanation == RecordExplanation.None);
        }

        if (filter.Direction == RecordDirection.In)
        {
            wanted = wanted.Where(record => record.Amount > 0);
        }
        else if (filter.Direction == RecordDirection.Out)
        {
            wanted = wanted.Where(record => record.Amount < 0);
        }

        foreach (var word in RecordSearch.Words(filter.Search))
        {
            // No record's amount is zero, so a word that is no number finds no record by its amount.
            var amount = RecordSearch.Amount(word) ?? 0;

            wanted = wanted.Where(record => EF.Functions.Collate(record.Description, AllotmentDbContext.SearchCollation).Contains(word)
                || (record.Note != null && EF.Functions.Collate(record.Note, AllotmentDbContext.SearchCollation).Contains(word))
                || (record.Line != null && EF.Functions.Collate(record.Line.Name, AllotmentDbContext.SearchCollation).Contains(word))
                || record.Shares.Any(share => visiblePoolIds.Contains(share.Plot!.PoolId) && EF.Functions.Collate(share.Plot.Name, AllotmentDbContext.SearchCollation).Contains(word))
                || record.Amount == amount
                || record.Amount == -amount);
        }

        // A plot a search names is one the user sees, of whichever pool: the record is given to it, or pays a
        // commitment that goes out of it.
        if (RecordSearch.Plots(filter.Search) is { Count: > 0 } plotNames)
        {
            var plots = await context.Plots.AsNoTracking().Where(plot => visiblePoolIds.Contains(plot.PoolId)).ToListAsync(token);

            foreach (var name in plotNames)
            {
                var plotIds = RecordSearch.PlotsNamed(name, plots);

                wanted = wanted.Where(record => record.Shares.Any(share => plotIds.Contains(share.PlotId))
                    || (record.Line != null && record.Line.Shares.Any(share => plotIds.Contains(share.PlotId))));
            }
        }

        // An account a search names is one of the pool's.
        if (RecordSearch.Accounts(filter.Search) is { Count: > 0 } accountNames)
        {
            var accounts = await context.Accounts.AsNoTracking().VisibleTo(userId).Where(account => account.PoolId == poolId).ToListAsync(token);

            foreach (var name in accountNames)
            {
                var accountIds = RecordSearch.AccountsNamed(name, accounts);

                wanted = wanted.Where(record => accountIds.Contains(record.AccountId));
            }
        }

        // A month or a year a search names: the record is of a day in it.
        foreach (var period in RecordSearch.Periods(filter.Search))
        {
            var firstDay = period.First.FirstDay;
            var dayAfter = period.Last.AddMonths(1).FirstDay;

            wanted = wanted.Where(record => record.Date >= firstDay && record.Date < dayAfter);
        }

        // A limit is about the size of an amount, whichever way the money went.
        foreach (var limit in RecordSearch.Limits(filter.Search))
        {
            var amount = limit.Amount;

            wanted = limit.Comparison switch
            {
                AmountComparison.More => wanted.Where(record => record.Amount > amount || record.Amount < -amount),
                AmountComparison.AtLeast => wanted.Where(record => record.Amount >= amount || record.Amount <= -amount),
                AmountComparison.Less => wanted.Where(record => record.Amount < amount && record.Amount > -amount),
                AmountComparison.AtMost => wanted.Where(record => record.Amount <= amount && record.Amount >= -amount),
                _ => wanted.Where(record => record.Amount == amount || record.Amount == -amount)
            };
        }

        return await LoadAsync(wanted, visiblePoolIds, filter.Month is null ? MostShown : null, token);
    }

    /// <summary>
    /// Returns how many records of a pool's accounts are not explained yet; 0 for a pool the user has no
    /// access to.
    /// </summary>
    public async Task<int> GetUnexplainedCountAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        return await context.Records.VisibleTo(userId).CountAsync(record => record.Account!.PoolId == poolId && record.Explanation == RecordExplanation.None, token);
    }

    /// <summary>
    /// Counts the records of a pool's accounts by what they were said to be: by the planned line each pays or
    /// is, and by each plot one is given to itself, of the plots the user sees. Nothing for a pool that is
    /// gone or not the user's to see.
    /// </summary>
    public async Task<RecordUses> GetUsesAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var records = context.Records.VisibleTo(userId).Where(record => record.Account!.PoolId == poolId);
        var plots = context.Plots.VisibleTo(userId);

        var byLine = await records
            .Where(record => record.PlannedLineId != null)
            .GroupBy(record => record.PlannedLineId!.Value)
            .Select(paid => new { LineId = paid.Key, Count = paid.Count() })
            .ToDictionaryAsync(paid => paid.LineId, paid => paid.Count, token);

        var byPlot = await records
            .SelectMany(record => record.Shares)
            .Where(share => plots.Any(plot => plot.Id == share.PlotId))
            .GroupBy(share => share.PlotId)
            .Select(given => new { PlotId = given.Key, Count = given.Count() })
            .ToDictionaryAsync(given => given.PlotId, given => given.Count, token);

        return new RecordUses(byLine, byPlot);
    }

    /// <summary>
    /// Returns the records of a pool's accounts that look like the payment of one of the pool's planned
    /// lines (D49), the newest first, each with the line. Only a record nobody said anything of is offered
    /// one, and nothing is changed here: <see cref="ExplainByLinesAsync"/> accepts what the user picks.
    /// </summary>
    public async Task<List<RecordOffer>> GetLineOffersAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var lines = await context.PlannedLines.AsNoTracking().VisibleTo(userId).Where(line => line.PoolId == poolId).ToListAsync(token);

        if (lines.Count == 0) return [];

        var open = await context.Records.AsNoTracking()
            .VisibleTo(userId)
            .Where(record => record.Account!.PoolId == poolId && (record.Explanation == RecordExplanation.None || (record.Explanation == RecordExplanation.Income && record.Amount > 0)))
            .Include(record => record.Account)
            .OrderByDescending(record => record.Date)
            .ThenByDescending(record => record.Id)
            .ToListAsync(token);

        return [.. LineOffers.Among(open, lines).Select(found => new RecordOffer(found.Record, found.Offer.Line, found.Offer.IsSure))];
    }

    /// <summary>
    /// Returns what repeats in the records of a pool's accounts with no planned line (D49), the largest in a
    /// year first: money out that pays no line and money in that is no line's, with the same words about a
    /// month or a few months apart, up to today. Each is offered as a commitment or an income and nothing
    /// is changed here: a line is made of one by <see cref="PlannedLineService"/>, and its records are then
    /// said to be it.
    /// </summary>
    public async Task<List<Repeat>> GetRepeatsAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var lines = await context.PlannedLines.AsNoTracking().VisibleTo(userId).Where(line => line.PoolId == poolId).ToListAsync(token);

        var plannable = await context.Records.AsNoTracking()
            .VisibleTo(userId)
            .Where(record => record.Account!.PoolId == poolId
                && ((record.Amount < 0 && (record.Explanation == RecordExplanation.None || record.Explanation == RecordExplanation.Plots))
                    || (record.Amount > 0 && record.Explanation == RecordExplanation.Income)))
            .Include(record => record.Account)
            .WithSharesFor(userId)
            .ToListAsync(token);

        return [.. Repeats.Among(plannable, lines, DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime))];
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

        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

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

        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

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
    /// <see cref="GetLineOffersAsync"/> that the user accepted, in one go. A record and a line that are not
    /// of one pool, or do not go the same way, are left alone, and so is what is not the user's to change.
    /// </summary>
    public async Task ExplainByLinesAsync(IReadOnlyDictionary<int, int> lineOfRecord, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(lineOfRecord);

        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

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
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var deleted = await context.Records.EditableBy(userId).Where(record => record.Id == recordId).ExecuteDeleteAsync(token);

        if (deleted == 0) return;

        changes.Notify(DataChange.Records);
    }

    // The records asked for, the newest first, each with its account, its line with the line's plots, and its
    // shares. A share's amount is worked out from all the parts of its record, in the order of the plots'
    // ids, and only then are the shares the user does not see left out, of the record and of its line.
    private static async Task<List<Record>> LoadAsync(IQueryable<Record> wanted, List<int> visiblePoolIds, int? atMost, CancellationToken token)
    {
        wanted = wanted
            .Include(record => record.Account)
            .Include(record => record.Line!)
            .ThenInclude(line => line.Shares.OrderBy(share => share.PlotId))
            .ThenInclude(share => share.Plot)
            .Include(record => record.Shares.OrderBy(share => share.PlotId))
            .ThenInclude(share => share.Plot!)
            .ThenInclude(plot => plot.Pool)
            .OrderByDescending(record => record.Date)
            .ThenByDescending(record => record.Id);

        if (atMost is { } count)
        {
            wanted = wanted.Take(count);
        }

        var records = await wanted.AsSplitQuery().ToListAsync(token);

        foreach (var record in records)
        {
            record.Line?.Shares.RemoveAll(share => !visiblePoolIds.Contains(share.Plot!.PoolId));
        }

        foreach (var record in records.Where(record => record.Shares.Count > 0))
        {
            var amounts = Shares.Split(record.Amount, [.. record.Shares.Select(share => share.Parts)], record.Account?.Currency ?? Currencies.Euro);

            for (var index = 0; index < record.Shares.Count; index++)
            {
                record.Shares[index].Amount = amounts[index];
            }

            record.Shares.RemoveAll(share => !visiblePoolIds.Contains(share.Plot!.PoolId));
        }

        return records;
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