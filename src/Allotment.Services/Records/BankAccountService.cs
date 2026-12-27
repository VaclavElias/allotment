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
    /// Creates an account, last in its pool, that holds what the user says, on the day the user says it for.
    /// Returns null when the pool is gone or not the user's to change.
    /// </summary>
    public async Task<BankAccount?> CreateAsync(int poolId, BankAccountInput input, CancellationToken token = default)
    {
        var said = Checked(input);
        var userId = currentUser.GetIdForCreating();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return null;

        var lastPosition = await context.BankAccounts.Where(account => account.PoolId == poolId).MaxAsync(account => (int?)account.Position, token) ?? 0;

        var account = new BankAccount
        {
            PoolId = poolId,
            Name = said.Name,
            Currency = said.Currency,
            NumberEnd = said.NumberEnd,
            StatedBalance = said.Balance,
            StatedOn = said.BalanceDate ?? today.Date,
            Position = lastPosition + 1,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        context.BankAccounts.Add(account);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);

        return account;
    }

    /// <summary>
    /// Changes an account's name, the end of its number and what it holds, with the day that is said for.
    /// Its currency is changed only while it has no record: a record is an amount in it. An account that is
    /// gone or not the user's to change is left alone.
    /// </summary>
    public async Task UpdateAsync(int accountId, BankAccountInput input, CancellationToken token = default)
    {
        var said = Checked(input);

        if (currentUser.GetIdForWriting() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var account = await context.BankAccounts.EditableBy(userId).SingleOrDefaultAsync(account => account.Id == accountId, token);

        if (account is null) return;

        if (account.Currency != said.Currency && await context.Records.AnyAsync(record => record.BankAccountId == accountId, token))
        {
            throw new ArgumentException($"An account with records keeps its currency: its records are amounts in {account.Currency}.", nameof(input));
        }

        account.Name = said.Name;
        account.Currency = said.Currency;
        account.NumberEnd = said.NumberEnd;
        account.StatedBalance = said.Balance;
        account.StatedOn = said.BalanceDate ?? today.Date;
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);
    }

    /// <summary>
    /// Deletes an account with its records and the imports of its statements. One that is gone or not the
    /// user's to change is left alone.
    /// </summary>
    public async Task DeleteAsync(int accountId, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.BankAccounts.EditableBy(userId).AnyAsync(account => account.Id == accountId, token)) return;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        // The records first: they hang on the account and on its imports, and only the account's side cascades.
        await context.Records.Where(record => record.BankAccountId == accountId).ExecuteDeleteAsync(token);
        await context.BankAccounts.Where(account => account.Id == accountId).ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Records);
    }

    // What the user said, with the name trimmed, the balance rounded to the currency and an empty end of the
    // number as none; it throws when something of it cannot be stored.
    private static BankAccountInput Checked(BankAccountInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var name = RequiredText.Trim(input.Name, BankAccount.NameMaxLength, "name of an account");

        if (!Currencies.IsKnown(input.Currency))
        {
            throw new ArgumentException($"'{input.Currency}' is not a currency Allotment offers. Use one of Currencies.Codes.", nameof(input));
        }

        var numberEnd = string.IsNullOrWhiteSpace(input.NumberEnd) ? null : input.NumberEnd.Trim();

        if (numberEnd is not null && (numberEnd.Length != BankAccount.NumberEndLength || !numberEnd.All(char.IsAsciiDigit)))
        {
            throw new ArgumentException("Of an account's number only its last four digits are kept: type four digits, or nothing.", nameof(input));
        }

        return input with { Name = name, NumberEnd = numberEnd, Balance = Currencies.Round(input.Balance, input.Currency) };
    }
}