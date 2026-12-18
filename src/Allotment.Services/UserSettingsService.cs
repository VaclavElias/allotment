namespace Allotment.Services;

/// <summary>
/// Reads and changes what the signed-in user has chosen for themselves.
/// </summary>
public class UserSettingsService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser)
{
    /// <summary>
    /// Returns the user's settings; the defaults when the user is gone.
    /// </summary>
    public async Task<UserSettings> GetAsync(CancellationToken token = default)
    {
        var userId = await currentUser.GetIdAsync();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var user = await context.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == userId, token);

        return user?.Settings ?? new UserSettings();
    }

    /// <summary>
    /// Sets the colour of the main buttons; <c>null</c> goes back to Allotment's own.
    /// </summary>
    public Task SetPrimaryColourAsync(Colour? colour, CancellationToken token = default) => ChangeAsync(settings => settings.PrimaryColour = colour, token);

    /// <summary>
    /// Sets how much room the rows of every list take.
    /// </summary>
    public Task SetDensityAsync(Density density, CancellationToken token = default) => ChangeAsync(settings => settings.Density = density, token);

    /// <summary>
    /// Remembers the season and whether the artwork should stay still.
    /// </summary>
    public Task SetSeasonAsync(Season season, bool reduceMotion, CancellationToken token = default) => ChangeAsync(settings =>
    {
        settings.Season = season;
        settings.ReduceMotion = reduceMotion;
    }, token);

    private async Task ChangeAsync(Action<UserSettings> change, CancellationToken token)
    {
        if (await currentUser.GetIdForWritingAsync() is not { } userId) return;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var user = await context.Users.SingleOrDefaultAsync(user => user.Id == userId, token);

        if (user is null) return;

        change(user.Settings);
        await context.SaveChangesAsync(token);
    }
}