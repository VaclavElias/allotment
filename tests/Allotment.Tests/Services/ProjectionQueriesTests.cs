namespace Allotment.Tests.Services;

public class ProjectionQueriesTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);
    private static readonly Month _march = new(2027, 3);

    [Fact]
    public async Task APoolsMonths_SayWhatComesIn_WhatEachPlotGetsAndHolds_AndWhatRemains()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (pool, rent, savings) = await SaveHouseholdAsync(user, token);
        var projections = services.GetRequiredService<ProjectionQueries>();

        var projection = await projections.GetPoolAsync(pool.Id, 3, _january, token);

        projection.Should().NotBeNull();
        projection.MissingRate.Should().BeNull();
        projection.Pool.Role.Should().Be(PoolRole.Owner);
        projection.Pool.Plots.Select(plot => plot.Name).Should().Equal("Rent", "Savings");
        projection.Months.Select(month => month.Month).Should().Equal(_january, new Month(2027, 2), _march);
        projection.Months.Select(month => (month.Sums.Income, month.Sums.Allotted, month.Sums.Remainder)).Should().Equal((2400m, 1100m, 1800m), (2400m, 1100m, 3100m), (2400m, 1100m, 4400m));

        var ofRent = projection.Months[0].Sums.Of(rent.Id);
        ofRent.Should().NotBeNull();
        (ofRent.Received, ofRent.Spent, ofRent.Balance).Should().Be((900m, 900m, 0m));
        projection.Months.Select(month => month.Sums.Of(savings.Id)?.Balance).Should().Equal(200m, 400m, 600m);
    }

    [Fact]
    public async Task TheMonthsBeforeTheFirst_AreWorkedOutAndLeftOut_AndAPoolIsNotShownBeforeItStarts()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (pool, _, savings) = await SaveHouseholdAsync(user, token);
        var projections = services.GetRequiredService<ProjectionQueries>();

        var fromMarch = await projections.GetPoolAsync(pool.Id, 2, _march, token);

        fromMarch.Should().NotBeNull();
        fromMarch.Months.Select(month => month.Month).Should().Equal(_march, new Month(2027, 4));
        fromMarch.Months[0].Sums.Remainder.Should().Be(4400m);
        (fromMarch.Months[0].Sums.Of(savings.Id)?.Balance).Should().Be(600m);

        var fromBeforeItsStart = await projections.GetPoolAsync(pool.Id, 2, new Month(2026, 11), token);

        fromBeforeItsStart.Should().NotBeNull();
        fromBeforeItsStart.Months.Select(month => month.Month).Should().Equal(_january, new Month(2027, 2));
    }

    [Fact]
    public async Task MoneyBetweenPools_IsConvertedAtTheUsersOwnRate_AndBothPoolsShowIt()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var roof = NewPlot("Roof");
        var house = NewPool(user, "House", "EUR");
        house.Plots.Add(roof);
        var home = NewPool(user, "Home", "GBP");
        home.Lines.Add(Income("Salary", 1000m, "GBP"));
        home.Rules.Add(new AllotmentRule { Plot = roof, Kind = AllotmentRuleKind.Fixed, Amount = 90m, Currency = "GBP", FromMonth = _january });
        await SaveAsync(token, house, home);
        await services.GetRequiredService<RateService>().SetPlanningRateAsync("GBP", 0.9m, token);
        var projections = services.GetRequiredService<ProjectionQueries>();

        var ofHome = await projections.GetPoolAsync(home.Id, 1, _january, token);
        var ofHouse = await projections.GetPoolAsync(house.Id, 1, _january, token);
        var ofRoof = await projections.GetPlotAsync(roof.Id, 2, _january, token);

        ofHome.Should().NotBeNull();
        ofHome.Rates.PlannedCurrencies.Should().Contain("GBP");
        (ofHome.Months[0].Sums.Allotted, ofHome.Months[0].Sums.Remainder).Should().Be((90m, 910m));

        // What went to the other pool is said for that pool, in both currencies, and in one where the months are converted.
        var other = ofHome.OtherPools.Should().ContainSingle().Which;
        other.Should().Be(new NamedPool(house.Id, "House", "EUR", house.Colour));
        ofHome.Months[0].Sums.GivenTo(other.Id).Should().Be((90m, 100m));
        ofHome.In("EUR").Months[0].Sums.GivenTo(other.Id).Should().Be((100m, 100m));
        ofHome.Months[0].Sums.GivenTo(null).Should().Be((0m, 0m), "nothing goes to a pool the user has no access to");
        ofHome.Months[0].Sums.Allotments.Should().ContainSingle().Which.Should().BeEquivalentTo(new { FromPoolId = home.Id, PlotId = roof.Id, ToPoolId = house.Id });

        ofHouse.Should().NotBeNull();
        (ofHouse.Months[0].Sums.Of(roof.Id)?.Received).Should().Be(100m);
        ofHouse.Months[0].Sums.GivenTo(ofHouse.OtherPools.Should().ContainSingle().Which.Id).Should().Be((0m, 0m), "the house gives the home nothing");

        ofRoof.Should().NotBeNull();
        (ofRoof.Plot.PoolName, ofRoof.Plot.Currency).Should().Be(("House", "EUR"));
        ofRoof.Months.Select(month => month.Sums.Balance).Should().Equal(100m, 200m);
        ofRoof.Months[0].Sums.Allotments.Should().ContainSingle().Which.FromPoolId.Should().Be(home.Id);
    }

    [Fact]
    public async Task APoolsMonths_AreWorkedOutOverEveryPoolTheyDependOn_HoweverFar_AndOverNoOther()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await using var friendDisposal = friendServices;

        // Home saves towards the roof, a plot of the friend's House, which a second pool of the friend's gives
        // to as well: what Home gives depends on what that pool gave, two steps away. The friend's third pool
        // has nothing to do with any of them, and plans in a currency nobody set a rate for.
        var roof = NewPlot("Roof");
        roof.Target = 1200m;
        roof.TargetMonth = new Month(2027, 6);
        var house = NewPool(friend, "House", "GBP");
        house.Plots.Add(roof);

        var fund = NewPool(friend, "Fund", "GBP", 5000m);
        fund.Rules.Add(new AllotmentRule { Plot = roof, Kind = AllotmentRuleKind.Fixed, Amount = 100m, Currency = "GBP", FromMonth = _january });

        var apart = NewPool(friend, "Apart", "GBP");
        apart.Lines.Add(Income("Royalties", 50m, "USD"));

        var home = NewPool(user, "Home", "GBP", 3000m);
        home.Members.Add(new PoolMember { UserId = friend.Id, Role = PoolRole.Viewer, AddedAt = _now });
        home.Rules.Add(new AllotmentRule { Plot = roof, Kind = AllotmentRuleKind.Target, FromMonth = _january });
        await SaveAsync(token, house, fund, apart, home);

        var forTheUser = await services.GetRequiredService<ProjectionQueries>().GetPoolAsync(home.Id, 3, _january, token);
        var forTheFriend = await friendServices.GetRequiredService<ProjectionQueries>().GetPoolAsync(home.Id, 3, _january, token);

        // The user has access to Home alone and the friend to all of it: the sums are the same for both.
        forTheUser.Should().NotBeNull();
        forTheFriend.Should().NotBeNull();
        forTheUser.MissingRate.Should().BeNull("Apart is not read for these months");
        forTheFriend.MissingRate.Should().BeNull();

        // The fund's 100 are in the roof before Home gives: 1,100 are left to save in six months, then 816.67
        // in five, then 553.34 in four. Without the fund it would be 200 a month.
        forTheUser.Months.Select(month => (month.Sums.Allotted, month.Sums.Remainder)).Should().Equal((183.33m, 2816.67m), (163.33m, 2653.34m), (138.34m, 2515m));
        forTheFriend.Months.Select(month => (month.Sums.Allotted, month.Sums.Remainder)).Should().Equal(forTheUser.Months.Select(month => (month.Sums.Allotted, month.Sums.Remainder)));

        // The user is handed what left Home and not where it went; the friend the plot and its pool.
        forTheUser.OtherPools.Should().BeEmpty();
        forTheUser.Months[0].Sums.Allotments.Should().ContainSingle().Which.Should().BeEquivalentTo(new { FromPoolId = home.Id, PlotId = (int?)null, ToPoolId = (int?)null });
        forTheFriend.OtherPools.Select(pool => pool.Name).Should().BeEquivalentTo("House", "Fund");
        forTheFriend.Months[0].Sums.Allotments.Should().ContainSingle().Which.Should().BeEquivalentTo(new { FromPoolId = home.Id, PlotId = roof.Id, ToPoolId = house.Id });
    }

    [Fact]
    public async Task ACurrencyWithNoRate_GivesNoMonths_AndIsNamed()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var plot = NewPlot("Bills");
        var pool = NewPool(user, "Home", "EUR");
        pool.Plots.Add(plot);

        // No test stores a reference rate for the Norwegian krone, and this user has no planning rate for it.
        pool.Lines.Add(Income("An invoice", 1000m, "NOK"));
        await SaveAsync(token, pool);
        var projections = services.GetRequiredService<ProjectionQueries>();

        var ofThePool = await projections.GetPoolAsync(pool.Id, 3, _january, token);
        var ofThePlot = await projections.GetPlotAsync(plot.Id, 3, _january, token);

        ofThePool.Should().NotBeNull();
        ofThePool.MissingRate.Should().Be("NOK");
        ofThePool.Months.Should().BeEmpty();
        ofThePlot.Should().NotBeNull();
        ofThePlot.MissingRate.Should().Be("NOK");
        ofThePlot.Months.Should().BeEmpty();

        // The standing falls back on what the plan opens with.
        var standing = await projections.GetStandingAsync(pool.Id, _march, token);

        standing.Should().NotBeNull();
        (standing.MissingRate, standing.Remainder).Should().Be(("NOK", 0m));
        standing.Balances.Should().BeEquivalentTo(new Dictionary<int, decimal> { [plot.Id] = 0m });
    }

    [Fact]
    public async Task TheOverview_SaysEachPoolsMonthInItsOwnCurrency_AndAddsThemUpInTheSummaryCurrency()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (home, _, _) = await SaveHouseholdAsync(user, token);
        var roof = NewPlot("Roof");
        var house = NewPool(user, "House", "EUR");
        house.Plots.Add(roof);
        await SaveAsync(token, house, new AllotmentRule { PoolId = home.Id, Plot = roof, Kind = AllotmentRuleKind.Fixed, Amount = 90m, Currency = "GBP", FromMonth = _january });
        await services.GetRequiredService<RateService>().SetPlanningRateAsync("GBP", 0.9m, token);
        var projections = services.GetRequiredService<ProjectionQueries>();

        var overview = await projections.GetOverviewAsync(2, _january, token);

        // Until one is picked, the summary currency is that of the first pool.
        overview.Currency.Should().Be("GBP");
        (await projections.GetSummaryCurrencyAsync(token)).Should().Be("GBP");
        overview.MissingRate.Should().BeNull();
        overview.Rates.PlannedCurrencies.Should().Contain("GBP");
        overview.Pools.Select(pool => pool.Pool.Name).Should().Equal("Home", "House");

        // Home takes 90 pounds more than the household's 1,100 for the roof, which House is given as 100 euros.
        overview.Pools[0].Own.Should().Be(new OverviewSums(2400m, 1190m, 900m, 1710m, 200m));
        overview.Pools[0].InSummary.Should().Be(overview.Pools[0].Own);
        overview.Pools[1].Own.Should().Be(new OverviewSums(0m, 0m, 0m, 0m, 100m));
        overview.Pools[1].InSummary.Should().Be(new OverviewSums(0m, 0m, 0m, 0m, 90m));

        overview.Months.Select(month => month.Month).Should().Equal(_january, new Month(2027, 2));
        overview.Months[0].Sums.Should().Be(new OverviewSums(2400m, 1190m, 900m, 1710m, 290m));
        overview.Months[1].Sums.Should().Be(new OverviewSums(2400m, 1190m, 900m, 2920m, 580m));

        // Each pool's own months stand behind the small line on its card, in the pool's own currency.
        overview.Pools[0].Months.Select(month => month.Sums.Remainder).Should().Equal(1710m, 2920m);
        overview.Pools[1].Months.Select(month => month.Sums.InPlots).Should().Equal(100m, 200m);

        await services.GetRequiredService<UserSettingsService>().SetSummaryCurrencyAsync("EUR", token);

        var inEuros = await projections.GetOverviewAsync(1, _january, token);

        inEuros.Currency.Should().Be("EUR");
        (await projections.GetSummaryCurrencyAsync(token)).Should().Be("EUR");
        inEuros.Pools[0].Own.Should().Be(new OverviewSums(2400m, 1190m, 900m, 1710m, 200m));
        inEuros.Pools[0].InSummary.Should().Be(new OverviewSums(2666.67m, 1322.22m, 1000m, 1900m, 222.22m));
        inEuros.Months[0].Sums.Should().Be(new OverviewSums(2666.67m, 1322.22m, 1000m, 1900m, 322.22m));
    }

    [Fact]
    public async Task APoolThatStartsLater_HasNoSumsOnTheOverview_UntilItDoes()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        await SaveHouseholdAsync(user, token);
        var projections = services.GetRequiredService<ProjectionQueries>();

        var overview = await projections.GetOverviewAsync(2, new Month(2026, 12), token);

        var pool = overview.Pools.Should().ContainSingle().Subject;
        (pool.Own, pool.InSummary).Should().Be((null, null));
        pool.Months.Should().ContainSingle().Which.Month.Should().Be(_january);
        overview.Months.Select(month => month.Sums).Should().Equal(OverviewSums.None, new OverviewSums(2400m, 1100m, 900m, 1800m, 200m));

        // Somebody with no pool has an overview with nothing in it, in euros.
        await using var strangers = await database.SignInNewUserAsync(token);
        var ofNothing = await strangers.GetRequiredService<ProjectionQueries>().GetOverviewAsync(1, _january, token);

        ofNothing.Currency.Should().Be("EUR");
        ofNothing.Pools.Should().BeEmpty();
        ofNothing.Months.Should().ContainSingle().Which.Sums.Should().Be(OverviewSums.None);
    }

    [Fact]
    public async Task ACurrencyWithNoRate_GivesTheOverviewsPoolsWithoutSums_AndIsNamed()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        await SaveHouseholdAsync(user, token);
        await services.GetRequiredService<RateService>().SetPlanningRateAsync("GBP", 0.9m, token);

        // No test stores a reference rate for the Norwegian krone, and this user has no planning rate for it.
        await services.GetRequiredService<UserSettingsService>().SetSummaryCurrencyAsync("NOK", token);

        var overview = await services.GetRequiredService<ProjectionQueries>().GetOverviewAsync(2, _january, token);

        (overview.Currency, overview.MissingRate).Should().Be(("NOK", "NOK"));
        overview.Months.Should().BeEmpty();

        var pool = overview.Pools.Should().ContainSingle().Subject;
        pool.Pool.Name.Should().Be("Home");
        (pool.Own, pool.InSummary).Should().Be((null, null));
    }

    [Fact]
    public async Task APoolsMonths_CanBeGivenInAnotherCurrency_ToLookAt()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (pool, rent, savings) = await SaveHouseholdAsync(user, token);
        await services.GetRequiredService<RateService>().SetPlanningRateAsync("GBP", 0.9m, token);

        var projection = await services.GetRequiredService<ProjectionQueries>().GetPoolAsync(pool.Id, 2, _january, token);

        projection.Should().NotBeNull();
        (projection.Currency, projection.IsConverted).Should().Be(("GBP", false));
        projection.In("GBP").Should().BeSameAs(projection);

        var inEuros = projection.In("EUR");

        (inEuros.Currency, inEuros.IsConverted, inEuros.MissingRate).Should().Be(("EUR", true, null));
        inEuros.Pool.Currency.Should().Be("GBP");
        inEuros.Months.Select(month => (month.Month, month.Sums.Income, month.Sums.Allotted, month.Sums.Remainder)).Should().Equal((_january, 2666.67m, 1222.22m, 2000m), (new Month(2027, 2), 2666.67m, 1222.22m, 3444.44m));
        (inEuros.Months[0].Sums.Of(rent.Id)?.Spent).Should().Be(1000m);
        (inEuros.Months[1].Sums.Of(savings.Id)?.Balance).Should().Be(444.44m);

        // The months that were asked for are as they were.
        projection.Months[0].Sums.Remainder.Should().Be(1800m);

        var inKroner = projection.In("NOK");

        (inKroner.MissingRate, inKroner.IsConverted).Should().Be(("NOK", false));
        inKroner.Months.Should().BeEmpty();
    }

    [Fact]
    public async Task APlotsMonths_BeginWithThePlot_AndFollowItsTarget()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var holiday = new Plot { Name = "Holiday", StartsOn = _march, OpeningBalance = 300m, Target = 1200m, TargetMonth = new Month(2027, 8), CreatedAt = _now };
        var pool = NewPool(user, "Home", "GBP");
        pool.Plots.Add(holiday);
        pool.Lines.Add(Income("Salary", 2000m, "GBP"));
        pool.Rules.Add(new AllotmentRule { Plot = holiday, Kind = AllotmentRuleKind.Target, FromMonth = _january });
        await SaveAsync(token, pool);

        var projection = await services.GetRequiredService<ProjectionQueries>().GetPlotAsync(holiday.Id, 3, _january, token);

        // 900 are missing in March and six months are left, August included.
        projection.Should().NotBeNull();
        projection.Months.Select(month => month.Month).Should().Equal(_march, new Month(2027, 4), new Month(2027, 5));
        projection.Months.Select(month => (month.Sums.Received, month.Sums.Balance)).Should().Equal((150m, 450m), (150m, 600m), (150m, 750m));
    }

    // What a plot's page shows: a year from this month, or as far as the month the plot's target is to be
    // reached in where that is later.
    [Fact]
    public async Task APlotsMonthsToItsTarget_AreAYear_OrAsManyAsReachTheTargetsMonth()
    {
        var token = TestContext.Current.CancellationToken;
        var user = await database.CreateUserAsync(token);
        await using var services = database.CreateServicesFor(user, new StandingClock(new DateTimeOffset(2027, 3, 10, 9, 0, 0, TimeSpan.Zero)));
        var savings = NewPlot("Savings");
        var holiday = new Plot { Name = "Holiday", StartsOn = _january, Target = 1200m, TargetMonth = new Month(2027, 8), CreatedAt = _now };
        var roof = new Plot { Name = "Roof", StartsOn = _january, Target = 9000m, TargetMonth = new Month(2028, 6), CreatedAt = _now };
        var someday = new Plot { Name = "Someday", StartsOn = _january, Target = 50000m, TargetMonth = new Month(2045, 1), CreatedAt = _now };
        var pool = NewPool(user, "Home", "GBP");
        pool.Plots.AddRange([savings, holiday, roof, someday]);
        pool.Lines.Add(Income("Salary", 2000m, "GBP"));
        await SaveAsync(token, pool);
        await using var strangers = await database.SignInNewUserAsync(token);
        var projections = services.GetRequiredService<ProjectionQueries>();

        async Task<(Month? First, Month? Last, int Count)> MonthsOfAsync(Plot plot)
        {
            var months = (await projections.GetPlotToTargetAsync(plot.Id, token))?.Months ?? [];

            return (months.FirstOrDefault()?.Month, months.LastOrDefault()?.Month, months.Count);
        }

        (await MonthsOfAsync(savings)).Should().Be((_march, new Month(2028, 2), 12), "a plot with no target shows a year");
        (await MonthsOfAsync(holiday)).Should().Be((_march, new Month(2028, 2), 12), "a target within the year does not shorten it");
        (await MonthsOfAsync(roof)).Should().Be((_march, new Month(2028, 6), 16), "the target's month is the last");
        (await MonthsOfAsync(someday)).Should().Be((_march, new Month(2037, 2), ProjectionQueries.MaxMonths), "and no plan is worked out further than ten years");
        (await strangers.GetRequiredService<ProjectionQueries>().GetPlotToTargetAsync(roof.Id, token)).Should().BeNull();
    }

    [Fact]
    public async Task SomebodyElsesPoolAndPlot_GiveNothing()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (pool, rent, _) = await SaveHouseholdAsync(user, token);
        await using var strangers = await database.SignInNewUserAsync(token);
        var projections = strangers.GetRequiredService<ProjectionQueries>();

        (await projections.GetPoolAsync(pool.Id, 3, _january, token)).Should().BeNull();
        (await projections.GetPlotAsync(rent.Id, 3, _january, token)).Should().BeNull();
        (await projections.GetStandingAsync(pool.Id, _march, token)).Should().BeNull();
    }

    [Fact]
    public async Task TheStanding_IsWhatTheMonthBeforeLeft_AndStartingAgain_PutsWhatIsTypedInItsPlace()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (pool, rent, savings) = await SaveHouseholdAsync(user, token);
        var later = new Plot { PoolId = pool.Id, Name = "Later", StartsOn = new Month(2027, 6), OpeningBalance = 50m, CreatedAt = _now };
        await SaveAsync(token, later);
        var projections = services.GetRequiredService<ProjectionQueries>();
        var pools = services.GetRequiredService<PoolService>();
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Plan) ? 1 : 0;

        var atItsStart = await projections.GetStandingAsync(pool.Id, _january, token);
        var inMarch = await projections.GetStandingAsync(pool.Id, _march, token);

        atItsStart.Should().NotBeNull();
        atItsStart.Remainder.Should().Be(500m);
        atItsStart.Balances.Should().BeEquivalentTo(new Dictionary<int, decimal> { [rent.Id] = 0m, [savings.Id] = 0m });
        inMarch.Should().NotBeNull();
        (inMarch.Month, inMarch.Remainder).Should().Be((_march, 3100m));
        inMarch.Balances.Should().BeEquivalentTo(new Dictionary<int, decimal> { [rent.Id] = 0m, [savings.Id] = 400m });

        // A stranger starts nothing again.
        await using var strangers = await database.SignInNewUserAsync(token);
        await strangers.GetRequiredService<PoolService>().StartAgainAsync(pool.Id, _march, 1m, new Dictionary<int, decimal> { [savings.Id] = 1m }, token);
        (await projections.GetStandingAsync(pool.Id, _march, token))!.Remainder.Should().Be(3100m);

        await pools.StartAgainAsync(pool.Id, _march, 4000.004m, new Dictionary<int, decimal> { [savings.Id] = 350m, [later.Id] = 999m }, token);

        changes.Should().Be(1);

        var stored = await pools.GetAsync(pool.Id, token);
        stored.Should().NotBeNull();
        (stored.StartsOn, stored.OpeningRemainder).Should().Be((_march, 4000m));

        // The plot that was named starts again; one that was not, and one that starts later, are as they were.
        stored.Plots.Select(plot => (plot.Name, plot.StartsOn, plot.OpeningBalance)).Should().Equal(("Rent", _january, 0m), ("Savings", _march, 350m), ("Later", new Month(2027, 6), 50m));

        var afterwards = await projections.GetPoolAsync(pool.Id, 1, _march, token);
        afterwards.Should().NotBeNull();
        afterwards.Months[0].Sums.Remainder.Should().Be(5300m);
        (afterwards.Months[0].Sums.Of(savings.Id)?.Balance).Should().Be(550m);
    }

    // A pool in pounds that starts in January 2027 with 500 unallotted: a salary of 2,400 on the 25th, a rent
    // of 900 on the 1st that its plot is given what it needs for, and 200 a month to savings.
    private async Task<(Pool Pool, Plot Rent, Plot Savings)> SaveHouseholdAsync(User user, CancellationToken token)
    {
        var rent = NewPlot("Rent");
        var savings = NewPlot("Savings");
        var pool = NewPool(user, "Home", "GBP", 500m);
        pool.Plots.Add(rent);
        pool.Plots.Add(savings);
        pool.Lines.Add(Income("Salary", 2400m, "GBP"));

        var theRent = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Rent", Amount = 900m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 1), IntervalMonths = 1, CreatedAt = _now };
        theRent.Shares.Add(new PlannedLineShare { Plot = rent });
        pool.Lines.Add(theRent);

        pool.Rules.Add(new AllotmentRule { Plot = rent, Kind = AllotmentRuleKind.Needs, FromMonth = _january });
        pool.Rules.Add(new AllotmentRule { Plot = savings, Kind = AllotmentRuleKind.Fixed, Amount = 200m, Currency = "GBP", FromMonth = _january });

        await SaveAsync(token, pool);

        return (pool, rent, savings);
    }

    private async Task SaveAsync(CancellationToken token, params object[] entities)
    {
        await using var context = database.CreateContext();

        context.AddRange(entities);
        await context.SaveChangesAsync(token);
    }

    private static Pool NewPool(User user, string name, string currency, decimal openingRemainder = 0) =>
        new() { OwnerId = user.Id, Name = name, Currency = currency, StartsOn = _january, OpeningRemainder = openingRemainder, CreatedAt = _now };

    private static Plot NewPlot(string name) => new() { Name = name, StartsOn = _january, CreatedAt = _now };

    private static PlannedLine Income(string name, decimal amount, string currency) =>
        new() { Kind = PlannedLineKind.Income, Name = name, Amount = amount, Currency = currency, StartsOn = new DateOnly(2027, 1, 25), IntervalMonths = 1, CreatedAt = _now };
}