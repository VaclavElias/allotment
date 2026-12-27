using Allotment.Infrastructure.Rates;

namespace Allotment.Services;

/// <summary>
/// Stores the reference rates of the latest day the source has. The rates are the same for everybody, so
/// this is no user's change: the app runs it at its start and once a day.
/// </summary>
public class ExchangeRateUpdater(IDbContextFactory<AllotmentDbContext> contextFactory, IExchangeRateSource source)
{
    /// <summary>
    /// Asks the source for its latest rates and stores those of the currencies Allotment offers that are not
    /// stored for that day yet. Returns how many were stored: none when the day is there already. What the
    /// source throws is left to whoever called.
    /// </summary>
    public async Task<int> UpdateAsync(CancellationToken token = default)
    {
        var latest = await source.GetLatestAsync(token);

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var stored = await context.ExchangeRates
            .Where(rate => rate.Date == latest.Date)
            .Select(rate => rate.Currency)
            .ToListAsync(token);

        var missing = latest.PerEuro
            .Where(rate => rate.Key != Currencies.Euro && Currencies.IsKnown(rate.Key) && !stored.Contains(rate.Key))
            .Select(rate => new ExchangeRate { Date = latest.Date, Currency = rate.Key, Rate = rate.Value })
            .ToList();

        context.ExchangeRates.AddRange(missing);
        await context.SaveChangesAsync(token);

        return missing.Count;
    }
}