namespace Allotment.Services;

/// <summary>
/// Reads the rates the signed-in user's sums use, and sets and clears the user's own planning rates. The
/// reference rates are the same for everybody and are stored by <see cref="ExchangeRateUpdater"/>; a planning
/// rate is one user's and moves nobody else's totals.
/// </summary>
public class RateService(IDbContextFactory<AllotmentDbContext> contextFactory, CurrentUser currentUser, ChangeNotifier changes)
{
    /// <summary>
    /// Returns the currencies other than the euro that the user's pools, planned lines and rules use, and
    /// those the user set a planning rate for, by code, each with its latest reference rate and the user's own.
    /// </summary>
    public async Task<List<CurrencyRate>> GetRatesAsync(CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var ofPools = await context.Pools.VisibleTo(userId).Select(pool => pool.Currency).Distinct().ToListAsync(token);
        var ofLines = await context.PlannedLines.VisibleTo(userId).Select(line => line.Currency).Distinct().ToListAsync(token);
        var ofRules = await context.AllotmentRules.VisibleTo(userId).Where(rule => rule.Currency != null).Select(rule => rule.Currency!).Distinct().ToListAsync(token);
        var planning = await context.PlanningRates.Where(rate => rate.UserId == userId).ToDictionaryAsync(rate => rate.Currency, rate => rate.Rate, token);

        var currencies = ofPools.Concat(ofLines).Concat(ofRules).Concat(planning.Keys)
            .Where(currency => currency != Currencies.Euro)
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

        var latest = await LatestAsync(context, token);

        return [.. currencies.Select(currency =>
        {
            var reference = latest.GetValueOrDefault(currency);

            return new CurrencyRate(currency, reference?.Rate, reference?.Date, planning.TryGetValue(currency, out var own) ? own : null);
        })];
    }

    /// <summary>
    /// Returns the rates the user's sums are worked out with: the latest reference rate of every currency,
    /// and the user's planning rate in its place where one is set.
    /// </summary>
    public async Task<RatesInUse> GetRatesInUseAsync(CancellationToken token = default)
    {
        var userId = currentUser.GetId();

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var latest = await LatestAsync(context, token);
        var planning = await context.PlanningRates.Where(rate => rate.UserId == userId).ToDictionaryAsync(rate => rate.Currency, rate => rate.Rate, token);

        var perEuro = latest.ToDictionary(rate => rate.Key, rate => rate.Value.Rate);

        foreach (var (currency, rate) in planning)
        {
            perEuro[currency] = rate;
        }

        var referenceDays = latest.Where(rate => !planning.ContainsKey(rate.Key)).Select(rate => rate.Value.Date).ToList();

        return new RatesInUse(new ExchangeRates(perEuro), referenceDays.Count > 0 ? referenceDays.Max() : null, [.. planning.Keys.Order(StringComparer.Ordinal)]);
    }

    /// <summary>
    /// Sets the user's own rate for a currency: the units of it that one euro buys. A rate that is the
    /// user's already is not written.
    /// </summary>
    public async Task<ChangeResult> SetPlanningRateAsync(string currency, decimal rate, CancellationToken token = default)
    {
        if (!Currencies.IsKnown(currency) || currency == Currencies.Euro)
        {
            throw new ArgumentException($"'{currency}' takes no rate. Use one of Currencies.Codes other than the euro, which every rate is against.", nameof(currency));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rate);

        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var stored = await context.PlanningRates.SingleOrDefaultAsync(planning => planning.UserId == userId && planning.Currency == currency, token);

        if (stored is null)
        {
            context.PlanningRates.Add(new PlanningRate { UserId = userId, Currency = currency, Rate = rate });
        }
        else
        {
            stored.Rate = rate;
        }

        if (await context.SaveChangesAsync(token) == 0) return ChangeResult.Unchanged;

        changes.Notify(DataChange.Rates);

        return ChangeResult.Stored;
    }

    /// <summary>
    /// Clears the user's own rate for a currency, so the reference rate is used again. With no rate of the
    /// user's there is nothing to change.
    /// </summary>
    public async Task<ChangeResult> ClearPlanningRateAsync(string currency, CancellationToken token = default)
    {
        if (currentUser.GetIdForWriting() is not { } userId) return ChangeResult.ReadOnly;

        await using var context = await contextFactory.CreateDbContextAsync(token);

        var deleted = await context.PlanningRates.Where(planning => planning.UserId == userId && planning.Currency == currency).ExecuteDeleteAsync(token);

        if (deleted == 0) return ChangeResult.Unchanged;

        changes.Notify(DataChange.Rates);

        return ChangeResult.Stored;
    }

    // The latest rate of each currency: a currency that was left out of the latest day keeps its last one.
    private static async Task<Dictionary<string, ExchangeRate>> LatestAsync(AllotmentDbContext context, CancellationToken token)
    {
        var rates = await context.ExchangeRates
            .AsNoTracking()
            .Where(rate => rate.Date == context.ExchangeRates.Where(other => other.Currency == rate.Currency).Max(other => other.Date))
            .ToListAsync(token);

        return rates.ToDictionary(rate => rate.Currency);
    }
}