namespace Allotment.Services;

/// <summary>
/// Deletes users with what they own, for an account and for an old demo alike. The caller holds the transaction.
/// A new table that hangs on a user without a cascade is deleted here first, in the order the foreign keys ask for.
/// </summary>
internal static class UserData
{
    /// <summary>
    /// Deletes the users; their logins go with them in the database.
    /// </summary>
    internal static async Task DeleteUsersAsync(AllotmentDbContext context, IReadOnlyCollection<int> userIds, CancellationToken token)
    {
        await context.Users.Where(user => userIds.Contains(user.Id)).ExecuteDeleteAsync(token);
    }
}