namespace Allotment.Infrastructure.Rates;

/// <summary>
/// Where the reference rates come from. The European Central Bank is the one source for now, and a test
/// stands in for it with rates of its own.
/// </summary>
public interface IExchangeRateSource
{
    /// <summary>
    /// The rates of the latest day the source has. Throws <see cref="HttpRequestException"/> when the source
    /// is not reached and <see cref="FormatException"/> when what it sent is not what is expected.
    /// </summary>
    Task<DailyRates> GetLatestAsync(CancellationToken token = default);
}