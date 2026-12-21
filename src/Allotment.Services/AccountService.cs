namespace Allotment.Services;

/// <summary>
/// Deletes what the signed-in user has in Allotment. It cannot be undone.
/// </summary>
public class AccountService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes)
{
    /// <summary>
    /// Deletes everything the user made: the pools the user owns, with all that is in them, and the user's
    /// planning rates. The account stays, with its settings and the user's place in the pools of others.
    /// </summary>
    public async Task DeleteDataAsync(CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        await UserData.DeleteAsync(context, [userId], token);
        await transaction.CommitAsync(token);

        changes.Notify(DataChange.Pools);
    }

    /// <summary>
    /// Deletes the user's account with everything in it and says whether it did: a read-only user keeps theirs.
    /// The cookie is still the browser's: the next request finds no user behind it and signs the browser out.
    /// </summary>
    public async Task<bool> DeleteAccountAsync(CancellationToken token = default)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return false;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        await using var transaction = await context.Database.BeginTransactionAsync(token);

        await UserData.DeleteUsersAsync(context, [userId], token);
        await transaction.CommitAsync(token);

        return true;
    }
}