namespace Allotment.Infrastructure.Rates;

/// <summary>
/// The European Central Bank's euro reference rates, published once on each of its working days, in the
/// afternoon. The file is small and public, and asks for no key.
/// </summary>
public sealed class EcbExchangeRateSource(HttpClient client) : IExchangeRateSource
{
    /// <summary>
    /// The address of the file with the rates of the latest day.
    /// </summary>
    public static readonly Uri DailyFile = new("https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml");

    public async Task<DailyRates> GetLatestAsync(CancellationToken token = default)
    {
        var xml = await client.GetStringAsync(DailyFile, token);

        return EcbRatesFile.Parse(xml);
    }
}