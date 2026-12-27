using Allotment.Infrastructure;
using Allotment.Infrastructure.Rates;

namespace Allotment.Tests.Services;

public class RateTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    // The shape of the European Central Bank's daily file, with made-up rates and a currency Allotment does not offer.
    private const string MadeUpFile = """
        <?xml version="1.0" encoding="UTF-8"?>
        <gesmes:Envelope xmlns:gesmes="http://www.gesmes.org/xml/2002-08-01" xmlns="http://www.ecb.int/vocabulary/2002-08-01/eurofxref">
            <gesmes:subject>Reference rates</gesmes:subject>
            <gesmes:Sender>
                <gesmes:name>A made-up bank</gesmes:name>
            </gesmes:Sender>
            <Cube>
                <Cube time="2026-12-18">
                    <Cube currency="USD" rate="1.25"/>
                    <Cube currency="GBP" rate="0.8"/>
                    <Cube currency="JPY" rate="150.5"/>
                    <Cube currency="QQQ" rate="3"/>
                </Cube>
            </Cube>
        </gesmes:Envelope>
        """;

    [Fact]
    public void TheFileOfRates_GivesItsDayAndItsRates()
    {
        var rates = EcbRatesFile.Parse(MadeUpFile);

        rates.Date.Should().Be(new DateOnly(2026, 12, 18));
        rates.PerEuro.Should().BeEquivalentTo(new Dictionary<string, decimal> { ["USD"] = 1.25m, ["GBP"] = 0.8m, ["JPY"] = 150.5m, ["QQQ"] = 3m });
    }

    [Theory]
    [InlineData("not a file of rates at all")]
    [InlineData("<Envelope><Cube><Cube currency=\"USD\" rate=\"1.25\"/></Cube></Envelope>")]
    [InlineData("<Envelope><Cube time=\"18 December\"><Cube currency=\"USD\" rate=\"1.25\"/></Cube></Envelope>")]
    [InlineData("<Envelope><Cube time=\"2026-12-18\"><Cube currency=\"USD\" rate=\"a lot\"/></Cube></Envelope>")]
    [InlineData("<Envelope><Cube time=\"2026-12-18\"><Cube currency=\"USD\" rate=\"0\"/></Cube></Envelope>")]
    [InlineData("<Envelope><Cube time=\"2026-12-18\"><Cube rate=\"1.25\"/></Cube></Envelope>")]
    public void AFileThatIsNotWhatIsExpected_IsRefused(string xml)
    {
        var act = () => EcbRatesFile.Parse(xml);

        act.Should().Throw<FormatException>();
    }

    [Fact]
    public async Task TheUpdater_StoresTheDayOnce_AndOnlyTheCurrenciesAllotmentOffers()
    {
        var token = TestContext.Current.CancellationToken;
        await ClearRatesAsync(token);
        await using var services = database.CreateServices();
        var updater = new ExchangeRateUpdater(services.GetRequiredService<IDbContextFactory<AllotmentDbContext>>(), new MadeUpSource(EcbRatesFile.Parse(MadeUpFile)));

        (await updater.UpdateAsync(token)).Should().Be(3);
        (await updater.UpdateAsync(token)).Should().Be(0);

        await using var context = database.CreateContext();

        var stored = await context.ExchangeRates.OrderBy(rate => rate.Currency).ToListAsync(token);
        stored.Select(rate => (rate.Date, rate.Currency, rate.Rate)).Should().Equal(
            (new DateOnly(2026, 12, 18), "GBP", 0.8m),
            (new DateOnly(2026, 12, 18), "JPY", 150.5m),
            (new DateOnly(2026, 12, 18), "USD", 1.25m));
    }

    [Fact]
    public async Task TheRatesOfAUser_AreThoseOfTheCurrenciesThePlanUses_EachWithItsLatestDayAndThePlanningRate()
    {
        var token = TestContext.Current.CancellationToken;
        await ClearRatesAsync(token);
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        await using var otherServices = await database.SignInNewUserAsync(token);

        // A pool in pounds with a line in dollars and a rule in francs; the yen is in nobody's plan.
        var plot = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var pool = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.Add(plot);
        pool.Lines.Add(new PlannedLine { Kind = PlannedLineKind.Income, Name = "An invoice", Amount = 100m, Currency = "USD", StartsOn = new DateOnly(2027, 1, 25), CreatedAt = _now });
        pool.Rules.Add(new AllotmentRule { Plot = plot, Kind = AllotmentRuleKind.Fixed, Amount = 20m, Currency = "CHF", FromMonth = _january });

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            context.AddRange(
                new ExchangeRate { Date = new DateOnly(2026, 12, 17), Currency = "GBP", Rate = 0.7m },
                new ExchangeRate { Date = new DateOnly(2026, 12, 18), Currency = "GBP", Rate = 0.8m },
                new ExchangeRate { Date = new DateOnly(2026, 12, 17), Currency = "USD", Rate = 1.2m },
                new ExchangeRate { Date = new DateOnly(2026, 12, 18), Currency = "JPY", Rate = 150.5m });
            await context.SaveChangesAsync(token);
        }

        var rateService = services.GetRequiredService<RateService>();
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Rates) ? 1 : 0;

        await rateService.SetPlanningRateAsync("USD", 1.1m, token);
        await rateService.SetPlanningRateAsync("USD", 1.3m, token);
        await rateService.SetPlanningRateAsync("SEK", 11m, token);
        await otherServices.GetRequiredService<RateService>().SetPlanningRateAsync("GBP", 0.5m, token);

        changes.Should().Be(3);
        (await rateService.GetRatesAsync(token)).Should().Equal(
            new CurrencyRate("CHF", null, null, null),
            new CurrencyRate("GBP", 0.8m, new DateOnly(2026, 12, 18), null),
            new CurrencyRate("SEK", null, null, 11m),
            new CurrencyRate("USD", 1.2m, new DateOnly(2026, 12, 17), 1.3m));

        // The sums use the planning rate in the place of the reference rate, and the other user's rate moves nothing.
        var inUse = await rateService.GetRatesInUseAsync(token);
        inUse.Day.Should().Be(new DateOnly(2026, 12, 18));
        inUse.PlannedCurrencies.Should().Equal("SEK", "USD");
        inUse.Rates.Convert(100m, "EUR", "USD").Should().Be(130m);
        inUse.Rates.Convert(100m, "EUR", "GBP").Should().Be(80m);
        inUse.Rates.Convert(100m, "EUR", "JPY").Should().Be(15050m);
        inUse.Rates.Convert(110m, "SEK", "EUR").Should().Be(10m);

        await rateService.ClearPlanningRateAsync("USD", token);
        await rateService.ClearPlanningRateAsync("USD", token);

        changes.Should().Be(4);
        (await rateService.GetRatesInUseAsync(token)).Rates.Convert(100m, "EUR", "USD").Should().Be(120m);
        (await otherServices.GetRequiredService<RateService>().GetRatesAsync(token)).Should().Equal(new CurrencyRate("GBP", 0.8m, new DateOnly(2026, 12, 18), 0.5m));
    }

    [Fact]
    public async Task APlanningRate_IsOfAKnownCurrencyOtherThanTheEuro_AndAboveZero()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var rateService = services.GetRequiredService<RateService>();

        var euro = () => rateService.SetPlanningRateAsync("EUR", 1m, token);
        var unknown = () => rateService.SetPlanningRateAsync("QQQ", 1m, token);
        var zero = () => rateService.SetPlanningRateAsync("USD", 0m, token);

        await euro.Should().ThrowAsync<ArgumentException>();
        await unknown.Should().ThrowAsync<ArgumentException>();
        await zero.Should().ThrowAsync<ArgumentOutOfRangeException>();

        (await rateService.GetRatesAsync(token)).Should().BeEmpty();
    }

    // The reference rates are the same for everybody, so each test of them starts with none.
    private async Task ClearRatesAsync(CancellationToken token)
    {
        await using var context = database.CreateContext();

        await context.ExchangeRates.ExecuteDeleteAsync(token);
    }

    private sealed class MadeUpSource(DailyRates rates) : IExchangeRateSource
    {
        public Task<DailyRates> GetLatestAsync(CancellationToken token = default) => Task.FromResult(rates);
    }
}