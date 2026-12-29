namespace Allotment.Services;

/// <summary>
/// Reads the records of the accounts of the pools the signed-in user has access to, as read models: the list
/// a filter asks for, how many are not explained, what they and the pool's rules lead to, the planned lines
/// they are offered and what repeats among them. It changes nothing: <see cref="RecordService"/> and
/// <see cref="ExplainingService"/> do. What the user sees of a record's plots is decided here and in
/// <see cref="Summaries"/>, so no page is handed the name of a plot of a pool the user has no access to (D66).
/// </summary>
public class RecordQueries(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, Today today)
{
    /// <summary>
    /// How many records of more than one month are given at once: the newest. A search finds the older ones,
    /// and of the unexplained the rest follow as these are explained.
    /// </summary>
    public const int MostShown = 200;

    /// <summary>
    /// Returns the records of the accounts of a pool the user has access to that a filter asks for, the
    /// newest first: those of one month, all of them, or of every month <see cref="MostShown"/> at most; the
    /// unexplained alone, money in alone or money out alone where it says so; and of these the ones its
    /// search finds, a plot it names, or asks for by its id, being one the record is given to or one its commitment goes out of, and
    /// an account it names the record's own. Each comes with its account's name and currency, the planned
    /// line it pays with the line's plots, and its parts with what each comes to, the plots and the parts as
    /// far as the user sees them.
    /// </summary>
    public async Task<List<RecordSummary>> GetPoolRecordsAsync(int poolId, RecordFilter filter, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var seenPlots = context.Plots.VisibleTo(userId);
        var wanted = context.Records.AsNoTracking().VisibleTo(userId).Where(record => record.BankAccount!.PoolId == poolId);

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
            // A word that is no number finds no record by its amount, not even a statement's row of nothing.
            var amount = RecordSearch.Amount(word);
            var isAmount = amount is not null;
            var sought = amount ?? 0;

            wanted = wanted.Where(record => EF.Functions.Collate(record.Description, AllotmentDbContext.SearchCollation).Contains(word)
                || (record.Note != null && EF.Functions.Collate(record.Note, AllotmentDbContext.SearchCollation).Contains(word))
                || (record.Line != null && EF.Functions.Collate(record.Line.Name, AllotmentDbContext.SearchCollation).Contains(word))
                || record.Shares.Any(share => seenPlots.Any(plot => plot.Id == share.PlotId && EF.Functions.Collate(plot.Name, AllotmentDbContext.SearchCollation).Contains(word)))
                || (isAmount && (record.Amount == sought || record.Amount == -sought)));
        }

        // A plot a search names is one the user sees, of whichever pool: the record is given to it, or pays a
        // commitment that goes out of it.
        if (RecordSearch.Plots(filter.Search) is { Count: > 0 } plotNames)
        {
            var plots = await seenPlots.AsNoTracking().Select(plot => new ValueTuple<int, string>(plot.Id, plot.Name)).ToListAsync(token);

            foreach (var name in plotNames)
            {
                var plotIds = RecordSearch.PlotsNamed(name, plots);

                wanted = wanted.Where(record => record.Shares.Any(share => plotIds.Contains(share.PlotId))
                    || (record.Line != null && record.Line.Shares.Any(share => plotIds.Contains(share.PlotId))));
            }
        }

        // The plot a link asks for by its id, which is one the user sees: the records a figure of it counted.
        if (filter.PlotId is { } plotId)
        {
            wanted = wanted.Where(record => seenPlots.Any(plot => plot.Id == plotId)
                && (record.Shares.Any(share => share.PlotId == plotId) || (record.Line != null && record.Line.Shares.Any(share => share.PlotId == plotId))));
        }

        // The planned line a link asks for by its id: the records that pay it, or are the income it is.
        if (filter.LineId is { } lineId)
        {
            wanted = wanted.Where(record => record.PlannedLineId == lineId);
        }

        // An account a search names is one of the pool's.
        if (RecordSearch.BankAccounts(filter.Search) is { Count: > 0 } accountNames)
        {
            var accounts = await context.BankAccounts.AsNoTracking().VisibleTo(userId).Where(account => account.PoolId == poolId).Select(account => new ValueTuple<int, string>(account.Id, account.Name)).ToListAsync(token);

            foreach (var name in accountNames)
            {
                var accountIds = RecordSearch.BankAccountsNamed(name, accounts);

                wanted = wanted.Where(record => accountIds.Contains(record.BankAccountId));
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

        wanted = wanted.OrderByDescending(record => record.Date).ThenByDescending(record => record.Id);

        if (filter.Month is null)
        {
            wanted = wanted.Take(MostShown);
        }

        // Each record with the ids of its line's plots and of its own, and the weights of its own: which of
        // the plots the user sees is asked next, by their ids, so a name that is not the user's is never read.
        var rows = await wanted
            .Select(record => new
            {
                record.Id,
                record.BankAccountId,
                AccountName = record.BankAccount!.Name,
                record.BankAccount.PoolId,
                record.BankAccount.Currency,
                record.Date,
                record.Description,
                record.Amount,
                record.Note,
                record.Explanation,
                IsFromStatement = record.RowKey != null,
                LineId = record.PlannedLineId,
                LineName = record.Line!.Name,
                LineKind = (PlannedLineKind?)record.Line!.Kind,
                LinePlotIds = record.Line!.Shares.OrderBy(share => share.PlotId).Select(share => share.PlotId).ToList(),
                Shares = record.Shares.OrderBy(share => share.PlotId).Select(share => new { share.PlotId, share.Parts }).ToList()
            })
            .AsSingleQuery()
            .ToListAsync(token);

        var seen = await Summaries.SeenPlotsAsync(context, userId, [.. rows.SelectMany(row => row.LinePlotIds.Concat(row.Shares.Select(share => share.PlotId))).Distinct()], token);

        return [.. rows.Select(row => new RecordSummary
        {
            Id = row.Id,
            BankAccountId = row.BankAccountId,
            BankAccountName = row.AccountName,
            PoolId = row.PoolId,
            Currency = row.Currency,
            Date = row.Date,
            Description = row.Description,
            Amount = row.Amount,
            Note = row.Note,
            Explanation = row.Explanation,
            IsFromStatement = row.IsFromStatement,
            Line = row is { LineId: { } lineId, LineKind: { } lineKind }
                ? new RecordLine(lineId, row.PoolId, row.LineName, lineKind, [.. row.LinePlotIds.Where(seen.ContainsKey).Select(plotId => seen[plotId])], row.LinePlotIds.Exists(plotId => !seen.ContainsKey(plotId)))
                : null,
            Shares = Summaries.PartsOf(row.Amount, row.Currency, row.Shares.ToDictionary(share => share.PlotId, share => share.Parts), seen),
            HasPartElsewhere = row.Shares.Exists(share => !seen.ContainsKey(share.PlotId))
        })];
    }

    /// <summary>
    /// Returns how many records of a pool's accounts are not explained yet; 0 for a pool the user has no
    /// access to.
    /// </summary>
    public async Task<int> GetUnexplainedCountAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        return await context.Records.VisibleTo(userId).CountAsync(record => record.BankAccount!.PoolId == poolId && record.Explanation == RecordExplanation.None, token);
    }

    /// <summary>
    /// Counts what leads to the planned lines and the plots of a pool: the records of the pool's accounts by
    /// the planned line each pays or is and by each plot one is given to itself, and the pool's record rules
    /// by the line or the plot each leads to. Only plots the user sees are counted. Nothing for a pool that
    /// is gone or not the user's to see.
    /// </summary>
    public async Task<RecordUses> GetUsesAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var records = context.Records.VisibleTo(userId).Where(record => record.BankAccount!.PoolId == poolId);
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

        var rules = await context.RecordRules.AsNoTracking()
            .VisibleTo(userId)
            .Where(rule => rule.PoolId == poolId && (rule.PlannedLineId != null || plots.Any(plot => plot.Id == rule.PlotId)))
            .Select(rule => new { rule.PlannedLineId, rule.PlotId })
            .ToListAsync(token);

        return new RecordUses(
            byLine,
            byPlot,
            rules.Where(rule => rule.PlannedLineId is not null).GroupBy(rule => rule.PlannedLineId!.Value).ToDictionary(led => led.Key, led => led.Count()),
            rules.Where(rule => rule.PlotId is not null).GroupBy(rule => rule.PlotId!.Value).ToDictionary(led => led.Key, led => led.Count()));
    }

    /// <summary>
    /// Returns the records of a pool's accounts that look like the payment of one of the pool's planned
    /// lines (D49), the newest first, each with the line. Only a record nobody said anything of is offered
    /// one, and nothing is changed here: <see cref="ExplainingService.ExplainByLinesAsync"/> accepts what the
    /// user picks.
    /// </summary>
    public async Task<List<RecordOffer>> GetLineOffersAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var lines = await CandidateLinesAsync(context, userId, poolId, token);

        if (lines.Count == 0) return [];

        var open = await context.Records.AsNoTracking()
            .VisibleTo(userId)
            .Open()
            .Where(record => record.BankAccount!.PoolId == poolId)
            .OrderByDescending(record => record.Date)
            .ThenByDescending(record => record.Id)
            .Select(record => new CandidateRecord(record.Id, record.Date, record.Description, record.Amount, record.BankAccount!.Currency, record.Explanation))
            .ToListAsync(token);

        return [.. LineOffers.Among(open, lines).Select(found => new RecordOffer(
            found.Record.Id,
            found.Record.Date,
            found.Record.Description,
            new Money(found.Record.Amount, found.Record.Currency),
            found.Offer.Line.Id,
            found.Offer.Line.Name,
            found.Offer.Line.Amount,
            found.Offer.IsSure))];
    }

    /// <summary>
    /// Returns what repeats in the records of a pool's accounts with no planned line (D49), the largest in a
    /// year first: money out that pays no line and money in that is no line's, with the same words about a
    /// month or a few months apart, up to today. Each is offered as a commitment or an income and nothing
    /// is changed here: a line is made of one, with its records, by <see cref="ExplainingService.PlanAsync"/>.
    /// One names the plot its records are given to only where the user sees every part of theirs.
    /// </summary>
    public async Task<List<Repeat>> GetRepeatsAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var lines = await CandidateLinesAsync(context, userId, poolId, token);
        var seenPlots = context.Plots.VisibleTo(userId);

        var plannable = await context.Records.AsNoTracking()
            .VisibleTo(userId)
            .Where(record => record.BankAccount!.PoolId == poolId
                && ((record.Amount < 0 && (record.Explanation == RecordExplanation.None || record.Explanation == RecordExplanation.Plots))
                    || (record.Amount > 0 && record.Explanation == RecordExplanation.Income)))
            .Select(record => new
            {
                record.Id,
                record.Date,
                record.Description,
                record.Amount,
                record.BankAccount!.Currency,
                record.Explanation,
                Shares = record.Shares.Select(share => new { share.PlotId, IsSeen = seenPlots.Any(plot => plot.Id == share.PlotId) }).ToList()
            })
            .ToListAsync(token);

        var candidates = plannable.Select(record => new CandidateRecord(record.Id, record.Date, record.Description, record.Amount, record.Currency, record.Explanation)
        {
            PlotIds = [.. record.Shares.Where(share => share.IsSeen).Select(share => share.PlotId)],
            HasPartElsewhere = record.Shares.Exists(share => !share.IsSeen)
        });

        return [.. Repeats.Among(candidates, lines, today.Date)];
    }

    // The planned lines of a pool, as LineOffers and Repeats look at them; none where the user has no
    // access to the pool.
    private static async Task<List<CandidateLine>> CandidateLinesAsync(AllotmentDbContext context, int userId, int poolId, CancellationToken token)
    {
        var lines = await context.PlannedLines.AsNoTracking().VisibleTo(userId).Where(line => line.PoolId == poolId).ToListAsync(token);

        return [.. lines.Select(line => new CandidateLine(line.Id, line.Name, line.Kind, new Money(line.Amount, line.Currency), new Schedule(line.StartsOn, line.IntervalMonths, line.EndsOn)))];
    }
}