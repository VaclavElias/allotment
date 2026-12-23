namespace Allotment.Services;

/// <summary>
/// Reads, creates, changes and deletes the accounts at a bank of the pools the signed-in user has access to.
/// An account is changed by its pool's owner and editors. The signed-in user's own account, the one that is
/// signed in with, is <see cref="AccountService"/>'s.
/// </summary>
public class BankAccountService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes, TimeProvider timeProvider)
{
    /// <summary>
    /// Returns the accounts of a pool the user has access to, in their order, each with what it holds, how
    /// many records it has and the day of the last one. What an account holds is what was said for a day and
    /// the records of the days after it.
    /// </summary>
    public async Task<List<AccountStanding>> GetPoolAccountsAsync(int poolId, CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var accounts = await context.Accounts.AsNoTracking()
            .VisibleTo(userId)
            .Where(account => account.PoolId == poolId)
            .OrderBy(account => account.Position)
            .ThenBy(account => account.Id)
            .Select(account => new
            {
                Account = account,
                Since = account.Records.Where(record => record.Date > account.StatedOn).Sum(record => record.Amount),
                Count = account.Records.Count,
                LastDate = account.Records.Max(record => (DateOnly?)record.Date)
            })
            .ToListAsync(token);

        return [.. accounts.Select(row => new AccountStanding(row.Account, row.Account.StatedBalance + row.Since, row.Count, row.LastDate))];
    }

    /// <summary>
    /// Creates an account, last in its pool, that holds what the user says, on the day the user says it for.
    /// Returns null when the pool is gone or not the user's to change.
    /// </summary>
    public async Task<Account?> CreateAsync(int poolId, AccountInput input, CancellationToken token = default)
    {
        var said = Checked(input);
        var userId = await currentUser.GetIdForCreatingAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Pools.EditableBy(userId).AnyAsync(pool => pool.Id == poolId, token)) return null;

        var lastPosition = await context.Accounts.Where(account => account.PoolId == poolId).MaxAsync(account => (int?)account.Position, token) ?? 0;

        var account = new Account
        {
            PoolId = poolId,
            Name = said.Name,
            Currency = said.Currency,
            NumberEnd = said.NumberEnd,
            StatedBalance = said.Balance,
            StatedOn = said.BalanceDate ?? Today,
            Position = lastPosition + 1,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        context.Accounts.Add(account);
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);

        return account;
    }

    /// <summary>
    /// Changes an account's name, the end of its number and what it holds, with the day that is said for.
    /// Its currency is changed only while it has no record: a record is an amount in it. An account that is
    /// gone or not the user's to change is left alone.
    /// </summary>
    public async Task UpdateAsync(int accountId, AccountInput input, CancellationToken token = default)
    {
        var said = Checked(input);

        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var account = await context.Accounts.EditableBy(userId).SingleOrDefaultAsync(account => account.Id == accountId, token);

        if (account is null) return;

        if (account.Currency != said.Currency && await context.Records.AnyAsync(record => record.AccountId == accountId, token))
        {
            throw new ArgumentException($"An account with records keeps its currency: its records are amounts in {account.Currency}.", nameof(input));
        }

        account.Name = said.Name;
        account.Currency = said.Currency;
        account.NumberEnd = said.NumberEnd;
        account.StatedBalance = said.Balance;
        account.StatedOn = said.BalanceDate ?? Today;
        await context.SaveChangesAsync(token);

        changes.Notify(DataChange.Records);
    }

    /// <summary>
    /// Deletes an account with its records and the imports of its statements. One that is gone or not the
    /// user's to change is left alone.
    /// </summary>
    public async Task DeleteAsync(int accountId, CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        if (!await context.Accounts.EditableBy(userId).AnyAsync(account => account.Id == accountId, token)) return;

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        // The records first: they hang on the account and on its imports, and only the account's side cascades.
        await context.Records.Where(record => record.AccountId == accountId).ExecuteDeleteAsync(token);
        await context.Accounts.Where(account => account.Id == accountId).ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Records);
    }

    private DateOnly Today => DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

    // What the user said, with the name trimmed, the balance rounded to the currency and an empty end of the
    // number as none; it throws when something of it cannot be stored.
    private static AccountInput Checked(AccountInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var name = RequiredText.Trim(input.Name, Account.NameMaxLength, "name of an account");

        if (!Currencies.IsKnown(input.Currency))
        {
            throw new ArgumentException($"'{input.Currency}' is not a currency Allotment offers. Use one of Currencies.Codes.", nameof(input));
        }

        var numberEnd = string.IsNullOrWhiteSpace(input.NumberEnd) ? null : input.NumberEnd.Trim();

        if (numberEnd is not null && (numberEnd.Length != Account.NumberEndLength || !numberEnd.All(char.IsAsciiDigit)))
        {
            throw new ArgumentException("Of an account's number only its last four digits are kept: type four digits, or nothing.", nameof(input));
        }

        return input with { Name = name, NumberEnd = numberEnd, Balance = Currencies.Round(input.Balance, input.Currency) };
    }
}