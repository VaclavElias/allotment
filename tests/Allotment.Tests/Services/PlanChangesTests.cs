namespace Allotment.Tests.Services;

/// <summary>
/// How a change of the pools, the plots, the lines, the rules, the accounts, the rates and the summary
/// currency ends, and what it tells (D53, D54): each says how it ended, and tells once, with the kinds a page
/// asks for and the pools it touched. A change that would change nothing, one that is refused and one of
/// something that is gone tell nobody.
/// </summary>
public class PlanChangesTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly Month _march = new(2027, 3);
    private static readonly DateOnly _day = new(2027, 1, 12);

    [Fact]
    public async Task AChangeOfAPool_SaysHowItEnded_AndTellsOnceWhatItChanged()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var poolService = services.GetRequiredService<PoolService>();
        var heard = Hear(services);

        var made = await poolService.CreateAsync("Home", "GBP", token);
        var poolId = made.Id;

        made.Should().Be(ChangeResult.Made(poolId));
        (await poolService.RenameAsync(poolId, "The home", token)).Should().Be(ChangeResult.Stored);
        (await poolService.RenameAsync(poolId, "  The home ", token)).Should().Be(ChangeResult.Unchanged);
        (await poolService.RenameAsync(poolId, "  ", token)).Outcome.Should().Be(ChangeOutcome.Refused);
        (await poolService.SetColourAsync(poolId, Colour.Sky, token)).Should().Be(ChangeResult.Stored);
        (await poolService.SetColourAsync(poolId, Colour.Sky, token)).Should().Be(ChangeResult.Unchanged);
        (await poolService.SetOpeningAsync(poolId, _march, 250m, token)).Should().Be(ChangeResult.Stored);
        (await poolService.SetOpeningAsync(poolId, _march, 250.004m, token)).Should().Be(ChangeResult.Unchanged, "it is the same once it is rounded");
        (await poolService.StartAgainAsync(poolId, _march, 250m, new Dictionary<int, decimal>(), token)).Should().Be(ChangeResult.Unchanged);
        (await poolService.StartAgainAsync(poolId, _march.AddMonths(1), 300m, new Dictionary<int, decimal>(), token)).Should().Be(ChangeResult.Stored);
        (await poolService.DeleteAsync(poolId, token)).Should().Be(ChangeResult.Stored);
        (await poolService.DeleteAsync(poolId, token)).Should().Be(ChangeResult.Gone);
        (await poolService.RenameAsync(poolId, "Gone", token)).Should().Be(ChangeResult.Gone);
        (await poolService.SetOpeningAsync(poolId, _march, 1m, token)).Should().Be(ChangeResult.Gone);

        // A name is shown on other pools' pages too, so a rename names no pool; a deletion takes plots, lines
        // and records with it, some of them shown on other pools' pages.
        heard.Select(Told).Should().Equal(
            Of("Pools", poolId),
            Of("Pools"),
            Of("Pools"),
            Of("Plan", poolId),
            Of("Plan", poolId),
            Of("Pools+Plots+Plan+Records"));
    }

    [Fact]
    public async Task AChangeOfAPlot_SaysHowItEnded_AndTellsOnceWhatItChanged()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var poolId = (await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token)).Id;
        var plotService = services.GetRequiredService<PlotService>();
        var heard = Hear(services);

        var made = await plotService.CreateAsync(poolId, "Holiday", token);
        var plotId = made.Id;

        made.Should().Be(ChangeResult.Made(plotId));
        (await plotService.RenameAsync(plotId, "The holiday", token)).Should().Be(ChangeResult.Stored);
        (await plotService.RenameAsync(plotId, " The holiday ", token)).Should().Be(ChangeResult.Unchanged);
        (await plotService.SetColourAsync(plotId, Colour.Ivy, token)).Should().Be(ChangeResult.Stored);
        (await plotService.SetColourAsync(plotId, Colour.Ivy, token)).Should().Be(ChangeResult.Unchanged);
        (await plotService.SetOpeningAsync(plotId, _march, 40m, token)).Should().Be(ChangeResult.Stored);
        (await plotService.SetOpeningAsync(plotId, _march, 40m, token)).Should().Be(ChangeResult.Unchanged);
        (await plotService.SetTargetAsync(plotId, 900m, _march.AddMonths(6), token)).Should().Be(ChangeResult.Stored);
        (await plotService.SetTargetAsync(plotId, 900m, _march.AddMonths(6), token)).Should().Be(ChangeResult.Unchanged);
        (await plotService.SetTargetAsync(plotId, null, null, token)).Should().Be(ChangeResult.Stored);
        (await plotService.DeleteAsync(plotId, token)).Should().Be(ChangeResult.Stored);
        (await plotService.DeleteAsync(plotId, token)).Should().Be(ChangeResult.Gone);
        (await plotService.SetTargetAsync(plotId, 900m, _march, token)).Should().Be(ChangeResult.Gone);

        heard.Select(Told).Should().Equal(
            Of("Plots", poolId),
            Of("Plots"),
            Of("Plots"),
            Of("Plan", poolId),
            Of("Plan", poolId),
            Of("Plan", poolId),
            Of("Plots+Plan+Records"));
    }

    // A commitment can be shared with a plot of another pool: both pools' months move with it, so both are named.
    [Fact]
    public async Task AChangeOfALine_TellsThePoolItIsIn_AndThePoolsOfItsPlots()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var poolService = services.GetRequiredService<PoolService>();
        var plotService = services.GetRequiredService<PlotService>();
        var homeId = (await poolService.CreateAsync("Home", "GBP", token)).Id;
        var workId = (await poolService.CreateAsync("Work", "GBP", token)).Id;
        var bills = (await plotService.CreateAsync(homeId, "Bills", token)).Id;
        var office = (await plotService.CreateAsync(workId, "Office", token)).Id;
        var lineService = services.GetRequiredService<PlannedLineService>();
        var heard = Hear(services);

        var energy = Line("Energy", 100m, new PlannedShareInput(bills, 2), new PlannedShareInput(office, 1));
        var made = await lineService.CreateAsync(homeId, PlannedLineKind.Commitment, energy, token);
        var lineId = made.Id;
        var salary = await lineService.CreateAsync(homeId, PlannedLineKind.Income, Line("Salary", 2400m), token);

        made.Should().Be(ChangeResult.Made(lineId));
        (await lineService.UpdateAsync(lineId, energy, await VersionAsync(lineId, token), token)).Should().Be(ChangeResult.Unchanged);
        (await lineService.UpdateAsync(lineId, energy with { Amount = 0m }, await VersionAsync(lineId, token), token)).Outcome.Should().Be(ChangeOutcome.Refused);
        (await lineService.UpdateAsync(lineId, energy with { Shares = [new PlannedShareInput(bills)] }, await VersionAsync(lineId, token), token)).Should().Be(ChangeResult.Stored);
        (await lineService.ChangeFromAsync(lineId, _day, 100m, token)).Should().Be(ChangeResult.Unchanged);
        (await lineService.ChangeFromAsync(lineId, _day, 0.004m, token)).Should().Be(ChangeResult.Refused(PlannedLineInput.AmountAboveZero));
        (await lineService.ChangeFromAsync(lineId, _day.AddMonths(3), 120m, token)).Should().Be(ChangeResult.Stored);
        (await lineService.ChangeFromAsync(lineId, _day.AddMonths(6), 130m, token)).Should().Be(ChangeResult.Refused(PlannedLineService.FallsNoMore), "it ends before then now");
        (await lineService.DeleteAsync(lineId, token)).Should().Be(ChangeResult.Stored);
        (await lineService.DeleteAsync(lineId, token)).Should().Be(ChangeResult.Gone);
        (await lineService.ChangeFromAsync(lineId, _day, 5m, token)).Should().Be(ChangeResult.Gone);
        (await lineService.DeleteAsync(salary.Id, token)).Should().Be(ChangeResult.Stored);

        // The share that was taken away is told as well: the other pool's months lose it. A deleted line takes
        // the record rules that lead to it, and the records it explained are plain again.
        heard.Select(Told).Should().Equal(
            Of("Plan", homeId, workId),
            Of("Plan", homeId),
            Of("Plan", homeId, workId),
            Of("Plan", homeId),
            Of("Plan+Records", homeId),
            Of("Plan+Records", homeId));
    }

    [Fact]
    public async Task AChangeOfARule_TellsThePoolItIsIn_AndThePoolOfThePlotItGivesTo()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var poolService = services.GetRequiredService<PoolService>();
        var plotService = services.GetRequiredService<PlotService>();
        var homeId = (await poolService.CreateAsync("Home", "GBP", token)).Id;
        var workId = (await poolService.CreateAsync("Work", "GBP", token)).Id;
        var bills = (await plotService.CreateAsync(homeId, "Bills", token)).Id;
        var office = (await plotService.CreateAsync(workId, "Office", token)).Id;
        var ruleService = services.GetRequiredService<AllotmentRuleService>();
        var heard = Hear(services);

        var toBills = new AllotmentRuleInput { PlotId = bills, Kind = AllotmentRuleKind.Fixed, Amount = 50m, Currency = "GBP", FromMonth = _march };
        var made = await ruleService.CreateAsync(homeId, toBills, token);
        var ruleId = made.Id;

        made.Should().Be(ChangeResult.Made(ruleId));
        (await ruleService.UpdateAsync(ruleId, toBills, token)).Should().Be(ChangeResult.Unchanged);
        (await ruleService.UpdateAsync(ruleId, toBills with { Amount = 0m }, token)).Outcome.Should().Be(ChangeOutcome.Refused);
        (await ruleService.UpdateAsync(ruleId, toBills with { Amount = 60m }, token)).Should().Be(ChangeResult.Stored);
        (await ruleService.UpdateAsync(ruleId, toBills with { Amount = 60m, PlotId = office }, token)).Should().Be(ChangeResult.Stored);
        (await ruleService.DeleteAsync(ruleId, token)).Should().Be(ChangeResult.Stored);
        (await ruleService.DeleteAsync(ruleId, token)).Should().Be(ChangeResult.Gone);
        (await ruleService.UpdateAsync(ruleId, toBills, token)).Should().Be(ChangeResult.Gone);

        // A rule that moves to another plot tells the pool it left as well as the one it went to.
        heard.Select(Told).Should().Equal(
            Of("Plan", homeId),
            Of("Plan", homeId),
            Of("Plan", homeId, workId),
            Of("Plan", homeId, workId));
    }

    [Fact]
    public async Task AChangeOfAnAccount_SaysHowItEnded_AndTellsOnceWhatItChanged()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var poolId = (await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token)).Id;
        var accountService = services.GetRequiredService<BankAccountService>();
        var heard = Hear(services);

        var current = new BankAccountInput { Name = "Current", Currency = "GBP", NumberEnd = "5678", Balance = 100m, BalanceDate = _day };
        var made = await accountService.CreateAsync(poolId, current, token);
        var accountId = made.Id;

        made.Should().Be(ChangeResult.Made(accountId));
        (await accountService.UpdateAsync(accountId, current with { Name = " Current ", NumberEnd = " 5678 " }, token)).Should().Be(ChangeResult.Unchanged);
        (await accountService.UpdateAsync(accountId, current with { NumberEnd = "56" }, token)).Outcome.Should().Be(ChangeOutcome.Refused);
        (await accountService.UpdateAsync(accountId, current with { Balance = 120m }, token)).Should().Be(ChangeResult.Stored);
        (await accountService.DeleteAsync(accountId, token)).Should().Be(ChangeResult.Stored);
        (await accountService.DeleteAsync(accountId, token)).Should().Be(ChangeResult.Gone);
        (await accountService.UpdateAsync(accountId, current, token)).Should().Be(ChangeResult.Gone);

        // The records of a deleted account can have been given to plots of other pools, so its notice names none.
        heard.Select(Told).Should().Equal(
            Of("Records", poolId),
            Of("Records", poolId),
            Of("Records"));
    }

    [Fact]
    public async Task ARateOfTheUsersOwn_IsToldWhenItIsAnother_AndNotWhenItIsTheSame()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var rateService = services.GetRequiredService<RateService>();
        var heard = Hear(services);

        (await rateService.SetPlanningRateAsync("USD", 1.1m, token)).Should().Be(ChangeResult.Stored);
        (await rateService.SetPlanningRateAsync("USD", 1.1m, token)).Should().Be(ChangeResult.Unchanged);
        (await rateService.SetPlanningRateAsync("USD", 1.2m, token)).Should().Be(ChangeResult.Stored);
        (await rateService.ClearPlanningRateAsync("USD", token)).Should().Be(ChangeResult.Stored);
        (await rateService.ClearPlanningRateAsync("USD", token)).Should().Be(ChangeResult.Unchanged);

        heard.Select(Told).Should().Equal(Of("Rates"), Of("Rates"), Of("Rates"));
    }

    // The overview is in the summary currency, and follows it as it follows the plan; no other setting moves a sum.
    [Fact]
    public async Task TheSummaryCurrency_IsToldWhenItIsAnother_AndNoOtherSettingIsTold()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var settingsService = services.GetRequiredService<UserSettingsService>();
        var heard = Hear(services);

        await settingsService.SetSummaryCurrencyAsync("CHF", token);
        await settingsService.SetSummaryCurrencyAsync("CHF", token);
        await settingsService.SetPrimaryColourAsync(Colour.Heather, token);
        await settingsService.SetDensityAsync(Density.Compact, token);
        await settingsService.SetSeasonAsync(Season.Spring, true, token);
        await settingsService.SetSummaryCurrencyAsync(null, token);
        await settingsService.SetSummaryCurrencyAsync(null, token);

        heard.Select(Told).Should().Equal(Of("SummaryCurrency"), Of("SummaryCurrency"));
        (await settingsService.GetAsync(token)).Should().BeEquivalentTo(new { SummaryCurrency = (string?)null, PrimaryColour = Colour.Heather, Density = Density.Compact, Season = Season.Spring });
    }

    // What the user's own window is told is what the user's other windows are told (Q38): a notice that names
    // pools still names them there.
    [Fact]
    public async Task AChange_IsToldInTheUsersOtherWindow_WithItsKindsAndItsPools()
    {
        var token = TestContext.Current.CancellationToken;
        var (here, user) = await database.CreateServicesForNewUserAsync(token);
        await using var hereDisposal = here;
        await using var there = database.CreateServicesFor(user);
        var relay = new ChangeRelay();
        using var hereJoined = relay.Join(user.Id, here.GetRequiredService<ChangeNotifier>(), work => work());
        using var thereJoined = relay.Join(user.Id, there.GetRequiredService<ChangeNotifier>(), work => work());
        var heardThere = Hear(there);

        var poolId = (await here.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token)).Id;
        await here.GetRequiredService<PoolService>().RenameAsync(poolId, "Home", token);
        await here.GetRequiredService<PlotService>().CreateAsync(poolId, "Bills", token);

        heardThere.Select(Told).Should().Equal(Of("Pools", poolId), Of("Plots", poolId));
        heardThere.Should().OnlyContain(notice => notice.IsFromElsewhere);
        (await there.GetRequiredService<PoolService>().GetAsync(poolId, token))!.Plots.Should().ContainSingle("the other window reads what the first one stored");
    }

    private static List<ChangeNotice> Hear(IServiceProvider services)
    {
        List<ChangeNotice> heard = [];
        services.GetRequiredService<ChangeNotifier>().Changed += heard.Add;

        return heard;
    }

    // A notice as a test compares it: its kinds in the order of the enum, and its pools in the order of their ids.
    private static (string Kinds, string Pools) Told(ChangeNotice notice) => (string.Join("+", notice.Kinds.Order()), string.Join(",", notice.PoolIds.Order()));

    private static (string Kinds, string Pools) Of(string kinds, params int[] poolIds) => (kinds, string.Join(",", poolIds.Order()));

    private static PlannedLineInput Line(string name, decimal amount, params PlannedShareInput[] shares) => new()
    {
        Name = name,
        Amount = amount,
        Currency = "GBP",
        StartsOn = _day,
        IntervalMonths = 1,
        Shares = shares
    };

    private async Task<byte[]> VersionAsync(int lineId, CancellationToken token)
    {
        await using var context = database.CreateContext();

        return await context.PlannedLines.Where(line => line.Id == lineId).Select(line => line.Version).SingleAsync(token);
    }
}