using Microsoft.Extensions.Logging;

namespace Allotment.Services;

/// <summary>
/// Finds the user behind an external sign-in, and creates the user the first time.
/// </summary>
public class UserService(IDbContextFactory<AllotmentDbContext> contextFactory, TimeProvider timeProvider, ILogger<UserService> logger)
{
    /// <summary>
    /// Returns the user for the sign-in, looked up by provider and provider key only. A first sign-in creates
    /// the user and the login in one transaction; a later one refreshes the profile. The email address finds
    /// nobody: not every provider verifies it, so two sign-ins are never joined by it.
    /// </summary>
    public async Task<User> SignInAsync(ExternalLogin login, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(login);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var user = await FindAsync(context, login, token);

        if (user is null)
        {
            return await CreateAsync(context, login, token);
        }

        user.DisplayName = login.DisplayName;
        user.Email = login.Email;
        user.AvatarUrl = login.AvatarUrl;
        await context.SaveChangesAsync(token);

        logger.LogInformation("User {UserId} signed in with {Provider}.", user.Id, login.Provider);

        return user;
    }

    /// <summary>
    /// Says whether the user still exists; a cookie can outlive its user.
    /// </summary>
    public async Task<bool> ExistsAsync(int userId, CancellationToken token = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(token);

        return await context.Users.AnyAsync(user => user.Id == userId, token);
    }

    private async Task<User> CreateAsync(AllotmentDbContext context, ExternalLogin login, CancellationToken token)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var user = new User { DisplayName = login.DisplayName, Email = login.Email, AvatarUrl = login.AvatarUrl, CreatedAt = now };
        user.Logins.Add(new UserLogin { Provider = login.Provider, ProviderKey = login.ProviderKey });

        context.Users.Add(user);

        try
        {
            await context.SaveChangesAsync(token);
        }
        catch (DbUpdateException)
        {
            // Two first sign-ins at once: the other request created the user, and the login's key refused this one.
            await using var retryContext = await contextFactory.CreateDbContextAsync(token);

            var existing = await FindAsync(retryContext, login, token);
            if (existing is null) throw;

            return existing;
        }

        logger.LogInformation("User {UserId} was created at a first sign-in with {Provider}.", user.Id, login.Provider);

        return user;
    }

    private static Task<User?> FindAsync(AllotmentDbContext context, ExternalLogin login, CancellationToken token) =>
        context.UserLogins
            .Where(userLogin => userLogin.Provider == login.Provider && userLogin.ProviderKey == login.ProviderKey)
            .Select(userLogin => userLogin.User)
            .SingleOrDefaultAsync(token);
}