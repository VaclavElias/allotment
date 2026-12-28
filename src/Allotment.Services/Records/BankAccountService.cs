namespace Allotment.Services;

/// <summary>
/// Reads, creates, changes and deletes the accounts at a bank of the pools the signed-in user has access to.
/// An account is changed by its pool's owner and editors. The signed-in user's own account, the one that is
/// signed in with, is <see cref="AccountService"/>'s.
/// </summary>
public class BankAccountService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, RateService rateService, TimeProvider timeProvider, Today today)
{
    /// <summary>
    /// Returns the accounts of a pool the user has access to, in their order, each with what it holds, how
    /// many records it has and the day of the last one. What an account holds is what was said for a day and
    /// the records of the days after it.
    /// </summary>
    public async Task<List<BankAccountSummary>> GetPoolAccountsAsync(int poolId, CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        return await context.BankAccounts.AsNoTracking()
            .VisibleTo(userId)
            .Where(account => account.PoolId == poolId)
            .OrderBy(account => account.Position)
            .ThenBy(account => account.Id)
            .Select(account => new BankAccountSummary
            {
                Id = account.Id,
                PoolId = account.PoolId,
                Name = account.Name,
                Currency = account.Currency,
                NumberEnd = account.NumberEnd,
                StatedBalance = account.StatedBalance,
                StatedOn = account.StatedOn,
                Balance = account.StatedBalance + account.Records.Where(record => record.Date > account.StatedOn).Sum(record => record.Amount),
                Records = account.Records.Count,
                LastDate = account.Records.Max(record => (DateOnly?)record.Date)
            })
            .ToListAsync(token);
    }

    /// <summary>
    /// Returns what the accounts of a pool held together at the end of a day, in the pool's currency: for
    /// each what was said for its day, with the records from then to the day added, or those from the day to
    /// then taken off where the day is the earlier one. An account in another currency is converted at the
    /// rates in use today. Null when the pool is gone or not shared with the user.
    /// </summary>
    public async Task<PoolHeld?> GetPoolHeldAsync(int poolId, DateOnly day, CancellationToken token = default)
    {
        var userId = currentUser.GetId();
        var rates = await rateService.GetRatesInUseAsync(token);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var pool = await context.Pools.AsNoTracking().VisibleTo(userId).SingleOrDefaultAsync(pool => pool.Id == poolId, token);

        if (pool is null) return null;

        var accounts = await context.BankAccounts.AsNoTracking()
            .VisibleTo(userId)
            .Where(account => account.PoolId == poolId)
            .Select(account => new
            {
                account.Currency,
                account.StatedBalance,
                Since = account.Records.Where(record => record.Date > account.StatedOn && record.Date <= day).Sum(record => record.Amount),
                Before = account.Records.Where(record => record.Date > day && record.Date <= account.StatedOn).Sum(record => record.Amount)
            })
            .ToListAsync(token);

        var convertedFrom = accounts.Select(account => account.Currency).Where(currency => currency != pool.Currency).Distinct().Order(StringComparer.Ordinal).ToList();

        try
        {
            var total = accounts.Sum(account => rates.Rates.Convert(account.StatedBalance + account.Since - account.Before, account.Currency, pool.Currency));

            return new PoolHeld(pool.Currency, day, total, accounts.Count, convertedFrom, rates);
        }
        catch (MissingRateException missing)
        {
            return new PoolHeld(pool.Currency, day, 0, accounts.Count, convertedFrom, rates, missing.Currency);
        }
    }

    /// <summary>
    /// Creates an account, last in its pool, that holds what the user says, on the day the user says it for,
    /// and says its id. What cannot be an account is refused with the sentence of
    /// <see cref="BankAccountInput.Refusal"/>, and a pool that is gone or not the user's to change is
    /// <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> CreateAsync(int poolId, BankAccountInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (input.Refusal() is { } refusal) return ChangeResult.Refused(refusal);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return ChangeResult.Gone;

        var lastPosition = await context.BankAccounts.Where(account => account.PoolId == poolId).MaxAsync(account => (int?)account.Position, token) ?? 0;

        // The name and the currency must be there from the start; Set says them again with the rest.
        var account = new BankAccount
        {
            PoolId = poolId,
            Name = input.Name.Trim(),
            Currency = input.Currency,
            Position = lastPosition + 1,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        Set(account, input);
        context.BankAccounts.Add(account);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records, poolId);

        return ChangeResult.Made(account.Id);
    }

    /// <summary>
    /// Changes an account's name, the end of its number and what it holds, with the day that is said for.
    /// Its currency is changed only while it has no record, since a record is an amount in it: with one the
    /// change is refused with a sentence. That is asked under the lock a record is added and a statement is
    /// read under, so none is added between the question and the write (D55). An account that is as asked
    /// already is not written, and one that is gone or not the user's to change is <see cref="ChangeOutcome.Gone"/>.
    /// </summary>
    public async Task<ChangeResult> UpdateAsync(int accountId, BankAccountInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        if (input.Refusal() is { } refusal) return ChangeResult.Refused(refusal);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        var account = await context.LockedBankAccount(accountId).EditableBy(userId).SingleOrDefaultAsync(token);

        if (account is null) return ChangeResult.Gone;

        if (account.Currency != input.Currency && await context.Records.AnyAsync(record => record.BankAccountId == accountId, token))
        {
            return ChangeResult.Refused($"An account with records keeps its currency: its records are amounts in {account.Currency}.");
        }

        Set(account, input);

        if (context.Entry(account).State == EntityState.Unchanged) return ChangeResult.Unchanged;

        await context.SaveChangesAsync(token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Records, account.PoolId);

        return ChangeResult.Stored;
    }

    /// <summary>
    /// Deletes an account with its records and the imports of its statements, under the lock a record is
    /// added or changed and a statement is read under: what is being stored in the account is stored first
    /// and goes with it, and the account's row is taken before its records, as a change of a record takes
    /// them, so the two do not wait for each other (D55). An account that is gone or not the user's to change
    /// is <see cref="ChangeOutcome.Gone"/>. Its records can be given to plots of other pools, so the notice
    /// names no pool.
    /// </summary>
    public async Task<ChangeResult> DeleteAsync(int accountId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        var found = await context.LockedBankAccount(accountId).EditableBy(userId).Select(account => account.Id).ToListAsync(token);

        if (found.Count == 0) return ChangeResult.Gone;

        // The records first: they hang on the account and on its imports, and only the account's side cascades.
        await context.Records.Where(record => record.BankAccountId == accountId).ExecuteDeleteAsync(token);
        await context.BankAccounts.Where(account => account.Id == accountId).ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Records);

        return ChangeResult.Stored;
    }

    // What the user said, as it is kept: the name trimmed, an empty end of the number as none, the balance
    // rounded to the currency and today where no day is said. The input has been checked (BankAccountInput.Refusal).
    private void Set(BankAccount account, BankAccountInput input)
    {
        account.Name = input.Name.Trim();
        account.Currency = input.Currency;
        account.NumberEnd = input.KeptNumberEnd;
        account.StatedBalance = Currencies.Round(input.Balance, input.Currency);
        account.StatedOn = input.BalanceDate ?? today.Date;
    }
}