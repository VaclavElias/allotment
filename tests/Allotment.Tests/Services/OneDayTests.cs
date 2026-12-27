namespace Allotment.Tests.Services;

/// <summary>
/// The services have one day (D57), which is the day of the app's zone. At midnight over the year's end, with a
/// clock whose day is not UTC's, what is made starts in the new month, and the plan and the records agree about
/// which month it is. When a row was written stays an instant in UTC.
/// </summary>
public class OneDayTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    // Half past eleven at night in UTC on the year's last day: an hour east of it the new year is half an hour old.
    private static readonly DateTimeOffset _yearsEnd = new(2026, 12, 31, 23, 30, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo _anHourEast = TimeZoneInfo.CreateCustomTimeZone("An hour east", TimeSpan.FromHours(1), "An hour east", "An hour east");

    [Fact]
    public async Task AnHourEastOfUtc_WhatIsMadeStartsInTheNewYear_AndThePlanAndTheRecordsAgreeAboutTheMonth()
    {
        var token = TestContext.Current.CancellationToken;
        var user = await database.CreateUserAsync(token);
        await using var services = database.CreateServicesFor(user, new StandingClock(_yearsEnd, _anHourEast));
        var january = new Month(2027, 1);

        var made = await MakeAsync(services, token);

        made.Pool.StartsOn.Should().Be(january);
        made.Plot.StartsOn.Should().Be(january);
        made.BankAccount.StatedOn.Should().Be(new DateOnly(2027, 1, 1));
        made.Pool.CreatedAt.Should().Be(_yearsEnd.UtcDateTime);

        var months = await MonthsNowAsync(services, made.Pool.Id, made.Plot.Id, 2027, token);

        months.Should().OnlyContain(month => month == january);
    }

    [Fact]
    public async Task InUtc_TheSameInstantIsStillDecember_ForAllOfThem()
    {
        var token = TestContext.Current.CancellationToken;
        var user = await database.CreateUserAsync(token);
        await using var services = database.CreateServicesFor(user, new StandingClock(_yearsEnd));
        var december = new Month(2026, 12);

        var made = await MakeAsync(services, token);

        made.Pool.StartsOn.Should().Be(december);
        made.Plot.StartsOn.Should().Be(december);
        made.BankAccount.StatedOn.Should().Be(new DateOnly(2026, 12, 31));
        made.Pool.CreatedAt.Should().Be(_yearsEnd.UtcDateTime);

        var months = await MonthsNowAsync(services, made.Pool.Id, made.Plot.Id, 2026, token);

        months.Should().OnlyContain(month => month == december);
    }

    // The app is given its zone by name, as the setting App:TimeZone says it, and it wins over the server's own.
    [Fact]
    public void TheZoneOfTheSetting_IsTheZoneOfTheServicesDay()
    {
        using var named = Services("Europe/Bratislava");
        using var notNamed = Services(null);
        using var empty = Services("  ");

        named.GetRequiredService<Today>().Date.Should().Be(new DateOnly(2027, 1, 1));
        notNamed.GetRequiredService<Today>().Date.Should().Be(new DateOnly(2026, 12, 31));
        empty.GetRequiredService<Today>().Date.Should().Be(new DateOnly(2026, 12, 31));
    }

    [Fact]
    public void AZoneTheServerDoesNotKnow_StopsTheAppAsItStarts_AndSaysWhichSetting()
    {
        var register = () => new ServiceCollection().AddAllotmentServices("Server=never-opened", "Nowhere/No_Such_Place");

        register.Should().Throw<InvalidOperationException>().WithMessage("*Nowhere/No_Such_Place*App:TimeZone*");
    }

    // The services as the app registers them, on a clock that stands at the year's end and whose own day is UTC's.
    private static ServiceProvider Services(string? timeZone) =>
        new ServiceCollection()
            .AddSingleton<TimeProvider>(new StandingClock(_yearsEnd))
            .AddAllotmentServices("Server=never-opened", timeZone)
            .BuildServiceProvider();

    private async Task<(Pool Pool, Plot Plot, BankAccount BankAccount)> MakeAsync(IServiceProvider services, CancellationToken token)
    {
        var pool = await database.MadePoolAsync(services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token), token);
        var plot = await database.MadePlotAsync(services.GetRequiredService<PlotService>().CreateAsync(pool.Id, "Food", token), token);
        var account = await database.MadeAccountAsync(services.GetRequiredService<BankAccountService>().CreateAsync(pool.Id, new BankAccountInput { Name = "Current", Currency = "GBP", Balance = 100m }, token), token);

        return (pool, plot, account);
    }

    // The month it is, as each of the plan's and the records' sums says it: the first of the months ahead of a
    // pool, of a plot and of the overview, where the pool's standing is taken, and the month a comparison calls now.
    private static async Task<Month[]> MonthsNowAsync(IServiceProvider services, int poolId, int plotId, int year, CancellationToken token)
    {
        var projections = services.GetRequiredService<ProjectionQueries>();
        var comparisons = services.GetRequiredService<ComparisonQueries>();

        var pool = await projections.GetPoolAsync(poolId, token: token);
        var plot = await projections.GetPlotAsync(plotId, token: token);
        var overview = await projections.GetOverviewAsync(token: token);
        var standing = await projections.GetStandingAsync(poolId, token: token);
        var poolCompared = await comparisons.GetPoolAsync(poolId, year, token: token);
        var plotCompared = await comparisons.GetPlotAsync(plotId, year, token);

        return [pool!.Months[0].Month, plot!.Months[0].Month, overview.Months[0].Month, standing!.Month, poolCompared!.Now, plotCompared!.Now];
    }
}