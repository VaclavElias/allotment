namespace Allotment.Tests.Services;

/// <summary>
/// The figures of the made-up household, held still: what the months ahead, the records and the two side by
/// side say to each of its three people, as it is written down under <c>Figures/</c>. Nothing here says how a
/// sum should be, only how it is: a change that moves a figure changes its file and says which.
/// </summary>
public class HouseholdFiguresTests(HouseholdDatabase database) : IClassFixture<HouseholdDatabase>
{
    private const int Months = 12;

    private static readonly Month _december = new(Household.Year, 12);

    public static TheoryData<string> People => [Household.OwnerName, Household.EditorName, Household.ViewerName];

    private Household Household => database.Household;

    [Theory]
    [MemberData(nameof(People))]
    public async Task TheMonthsAhead_OfEachPool(string who)
    {
        var token = TestContext.Current.CancellationToken;
        var person = Household.PersonOf(who);
        await using var services = Household.SignIn(person);
        var projections = services.GetRequiredService<ProjectionService>();
        var said = new FigureLines(Household);
        var lines = new List<string>();

        foreach (var pool in Household.PoolsSeenBy(person))
        {
            var months = await projections.GetPoolAsync(pool.Id, Months, Household.January, token);

            months.Should().NotBeNull();
            lines.AddRange(said.Of(months));
        }

        FiguresFile.ShouldSay($"{who}-months", lines);
    }

    [Theory]
    [MemberData(nameof(People))]
    public async Task TheMonthsAhead_OfEachPool_LookedAtInTheOtherCurrency(string who)
    {
        var token = TestContext.Current.CancellationToken;
        var person = Household.PersonOf(who);
        await using var services = Household.SignIn(person);
        var projections = services.GetRequiredService<ProjectionService>();
        var said = new FigureLines(Household);
        var lines = new List<string>();

        foreach (var pool in Household.PoolsSeenBy(person))
        {
            var months = await projections.GetPoolAsync(pool.Id, Months, Household.January, token);

            months.Should().NotBeNull();
            lines.AddRange(said.Of(months.In(Other(pool.Currency))));
        }

        FiguresFile.ShouldSay($"{who}-months-converted", lines);
    }

    [Theory]
    [MemberData(nameof(People))]
    public async Task TheMonthsAhead_OfEachPlot(string who)
    {
        var token = TestContext.Current.CancellationToken;
        var person = Household.PersonOf(who);
        await using var services = Household.SignIn(person);
        var projections = services.GetRequiredService<ProjectionService>();
        var said = new FigureLines(Household);
        var lines = new List<string>();

        foreach (var plot in Household.PlotsSeenBy(person))
        {
            var months = await projections.GetPlotAsync(plot.Id, Months, Household.January, token);

            months.Should().NotBeNull();
            lines.AddRange(said.Of(months));
        }

        FiguresFile.ShouldSay($"{who}-plots", lines);
    }

    [Theory]
    [MemberData(nameof(People))]
    public async Task AllPoolsTogether_AndWhatEachHasAtTheStartOfTheMonth(string who)
    {
        var token = TestContext.Current.CancellationToken;
        var person = Household.PersonOf(who);
        await using var services = Household.SignIn(person);
        var projections = services.GetRequiredService<ProjectionService>();
        var said = new FigureLines(Household);
        var lines = said.Of(await projections.GetOverviewAsync(Months, Household.January, token)).ToList();

        foreach (var pool in Household.PoolsSeenBy(person))
        {
            var standing = await projections.GetStandingAsync(pool.Id, token: token);

            standing.Should().NotBeNull();
            lines.AddRange(said.Of(standing, pool));
        }

        FiguresFile.ShouldSay($"{who}-overview", lines);
    }

    [Theory]
    [MemberData(nameof(People))]
    public async Task WhatTheRecordsSay_OfEachPoolAndPlot_AndWhatTheAccountsHold(string who)
    {
        var token = TestContext.Current.CancellationToken;
        var person = Household.PersonOf(who);
        await using var services = Household.SignIn(person);
        var recorded = services.GetRequiredService<RecordedService>();
        var accounts = services.GetRequiredService<BankAccountService>();
        var said = new FigureLines(Household);
        var lines = new List<string>();

        foreach (var pool in Household.PoolsSeenBy(person))
        {
            var own = await recorded.GetPoolAsync(pool.Id, Household.January, _december, token: token);
            var converted = await recorded.GetPoolAsync(pool.Id, Household.January, _december, Other(pool.Currency), token);
            var held = await accounts.GetPoolHeldAsync(pool.Id, DateOnly.FromDateTime(Household.Now.UtcDateTime), token);

            own.Should().NotBeNull();
            converted.Should().NotBeNull();
            held.Should().NotBeNull();
            lines.AddRange(said.Of(own, pool));
            lines.AddRange(said.Of(converted, pool));
            lines.AddRange(FigureLines.Of(held, pool, await accounts.GetPoolAccountsAsync(pool.Id, token)));
        }

        foreach (var plot in Household.PlotsSeenBy(person))
        {
            var ofThePlot = await recorded.GetPlotAsync(plot.Id, Household.January, _december, token);

            ofThePlot.Should().NotBeNull();
            lines.AddRange(said.Of(ofThePlot, plot));
        }

        FiguresFile.ShouldSay($"{who}-records", lines);
    }

    [Theory]
    [MemberData(nameof(People))]
    public async Task PlannedAndReal_OfEachPoolAndPlot(string who)
    {
        var token = TestContext.Current.CancellationToken;
        var person = Household.PersonOf(who);
        await using var services = Household.SignIn(person);
        var comparisons = services.GetRequiredService<ComparisonService>();
        var said = new FigureLines(Household);
        var lines = new List<string>();

        foreach (var pool in Household.PoolsSeenBy(person))
        {
            var own = await comparisons.GetPoolAsync(pool.Id, Household.Year, token: token);
            var converted = await comparisons.GetPoolAsync(pool.Id, Household.Year, Other(pool.Currency), token);

            own.Should().NotBeNull();
            converted.Should().NotBeNull();
            lines.AddRange(said.Of(own));
            lines.AddRange(said.Of(converted));
        }

        foreach (var plot in Household.PlotsSeenBy(person))
        {
            var ofThePlot = await comparisons.GetPlotAsync(plot.Id, Household.Year, token);

            ofThePlot.Should().NotBeNull();
            lines.AddRange(said.Of(ofThePlot));
        }

        FiguresFile.ShouldSay($"{who}-compared", lines);
    }

    [Theory]
    [MemberData(nameof(People))]
    public async Task WhatEachIsHanded_OfTheOwnersTwoPools(string who)
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = Household.SignIn(Household.PersonOf(who));

        List<string> lines = [.. await HandedLines.OfAsync(services, Household.Everyday, token), .. await HandedLines.OfAsync(services, Household.Together, token)];

        FiguresFile.ShouldSay($"{who}-handed", lines);
    }

    // The household has two currencies: a result is looked at in its own and in the other.
    private static string Other(string currency) => currency == "EUR" ? "GBP" : "EUR";
}