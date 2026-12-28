namespace Allotment.Services;

/// <summary>
/// Reads and changes what the signed-in user has chosen for themselves. What a setting does to every page
/// sits on the page as it is sent, so the menu that changes it loads the page again; the currency of the
/// totals is told to the pages (<see cref="DataChange.SummaryCurrency"/>), which work their sums out again.
/// Its changes answer nothing, and not with a <see cref="ChangeResult"/>: the menu that makes one has nothing
/// to show of how it ended.
/// </summary>
public class UserSettingsService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes)
{
    /// <summary>
    /// Returns the user's settings; the defaults when the user is gone.
    /// </summary>
    public async Task<UserSettings> GetAsync(CancellationToken token = default)
    {
        var userId = currentUser.GetId();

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
    /// Sets the currency the totals across pools are in; <c>null</c> goes back to that of the first pool.
    /// The pages are told where it is another than before (D54).
    /// </summary>
    public async Task SetSummaryCurrencyAsync(string? currency, CancellationToken token = default)
    {
        if (currency is not null && !Currencies.IsKnown(currency))
        {
            throw new ArgumentException($"'{currency}' is not a currency Allotment knows. Use one of Currencies.Codes, or null for the currency of the first pool.", nameof(currency));
        }

        if (await ChangeAsync(settings => settings.SummaryCurrency = currency, token))
        {
            changes.Notify(DataChange.SummaryCurrency);
        }
    }

    /// <summary>
    /// Remembers the season and whether the artwork should stay still.
    /// </summary>
    public Task SetSeasonAsync(Season season, bool reduceMotion, CancellationToken token = default) => ChangeAsync(settings =>
    {
        settings.Season = season;
        settings.ReduceMotion = reduceMotion;
    }, token);

    // Changes the settings, and says whether anything was written: settings that are as asked already are not.
    private async Task<bool> ChangeAsync(Action<UserSettings> change, CancellationToken token)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return false;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var user = await context.Users.SingleOrDefaultAsync(user => user.Id == userId, token);

        if (user is null) return false;

        change(user.Settings);

        return await context.SaveChangesAsync(token) > 0;
    }
}