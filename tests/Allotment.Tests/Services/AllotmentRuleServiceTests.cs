namespace Allotment.Tests.Services;

public class AllotmentRuleServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public async Task ARuleOfEachKind_IsCreatedWithWhatItsKindAsksFor_AndListedInItsOrder()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await database.MadePoolAsync(services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token), token);
        var plotService = services.GetRequiredService<PlotService>();
        var bills = await plotService.CreateAsync(pool.Id, "Bills", token);
        var holiday = await plotService.CreateAsync(pool.Id, "Holiday", token);
        var ruleService = services.GetRequiredService<AllotmentRuleService>();
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Plan) ? 1 : 0;

        // What a kind has no use for is left out of what is stored, whatever the input holds.
        await ruleService.CreateAsync(pool.Id, Input(bills.Id, AllotmentRuleKind.Needs) with { Amount = 5m, Currency = "GBP", Percentage = 5m }, token);
        await ruleService.CreateAsync(pool.Id, Input(holiday.Id, AllotmentRuleKind.Fixed) with { Amount = 50.456m, Currency = "EUR", Percentage = 5m }, token);
        await ruleService.CreateAsync(pool.Id, Input(holiday.Id, AllotmentRuleKind.Percentage) with { Percentage = 12.5m, Amount = 5m, UntilMonth = new Month(2027, 12) }, token);
        var last = await ruleService.CreateAsync(pool.Id, Input(holiday.Id, AllotmentRuleKind.Target), token);

        last.MadeId.Should().NotBeNull();
        changes.Should().Be(4);

        var rules = await ruleService.GetPoolRulesAsync(pool.Id, token);

        rules.Select(rule => rule.Formula).Should().Equal(
            new RuleFormula(AllotmentRuleKind.Needs, null, null, _january, null),
            new RuleFormula(AllotmentRuleKind.Fixed, new Money(50.46m, "EUR"), null, _january, null),
            new RuleFormula(AllotmentRuleKind.Percentage, null, 12.5m, _january, new Month(2027, 12)),
            new RuleFormula(AllotmentRuleKind.Target, null, null, _january, null));
        rules.Select(rule => rule.Plot?.Id).Should().Equal(bills.Id, holiday.Id, holiday.Id, holiday.Id);
        rules.Select(rule => rule.Id).Should().BeInAscendingOrder("they come in the order they were added in").And.OnlyHaveUniqueItems();
        rules.Should().OnlyContain(rule => rule.TakesFrom(pool.Id) && rule.From!.Name == "Home" && rule.To!.Name == "Home" && rule.Plot!.PoolName == "Home");

        (await ruleService.GetPlotRulesAsync(holiday.Id, token)).Should().HaveCount(3);
        (await ruleService.GetPlotRulesAsync(bills.Id, token)).Should().ContainSingle();
    }

    [Fact]
    public async Task WhatARuleCannotBe_IsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plot = await services.GetRequiredService<PlotService>().CreateAsync(pool.Id, "Bills", token);
        var ruleService = services.GetRequiredService<AllotmentRuleService>();

        AllotmentRuleInput[] refused =
        [
            Input(plot.Id, AllotmentRuleKind.Fixed),
            Input(plot.Id, AllotmentRuleKind.Fixed) with { Amount = 0m, Currency = "GBP" },
            Input(plot.Id, AllotmentRuleKind.Fixed) with { Amount = 10m },
            Input(plot.Id, AllotmentRuleKind.Fixed) with { Amount = 10m, Currency = "XXX" },
            Input(plot.Id, AllotmentRuleKind.Percentage),
            Input(plot.Id, AllotmentRuleKind.Percentage) with { Percentage = 0m },
            Input(plot.Id, AllotmentRuleKind.Percentage) with { Percentage = 100.01m },
            Input(plot.Id, AllotmentRuleKind.Target) with { UntilMonth = new Month(2026, 12) }
        ];

        foreach (var input in refused)
        {
            var result = await ruleService.CreateAsync(pool.Id, input, token);

            result.Outcome.Should().Be(ChangeOutcome.Refused, input.ToString());
            result.Refusal.Should().NotBeNullOrWhiteSpace("a refusal says what is wrong");
        }

        // A kind there is none of is a mistake of the code that asks, which no dialog lets through.
        var unknownKind = () => ruleService.CreateAsync(pool.Id, Input(plot.Id, (AllotmentRuleKind)99), token);

        await unknownKind.Should().ThrowAsync<ArgumentException>();
        (await ruleService.GetPoolRulesAsync(pool.Id, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task APlot_HasOneRuleForWhatItsCommitmentsNeed()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plotService = services.GetRequiredService<PlotService>();
        var bills = await plotService.CreateAsync(pool.Id, "Bills", token);
        var food = await plotService.CreateAsync(pool.Id, "Food", token);
        var ruleService = services.GetRequiredService<AllotmentRuleService>();
        var needs = await ruleService.CreateAsync(pool.Id, Input(bills.Id, AllotmentRuleKind.Needs), token);
        var fixedRule = await ruleService.CreateAsync(pool.Id, Input(food.Id, AllotmentRuleKind.Fixed) with { Amount = 10m, Currency = "GBP" }, token);

        (await ruleService.CreateAsync(pool.Id, Input(bills.Id, AllotmentRuleKind.Needs), token)).Should().Be(ChangeResult.Refused(AllotmentRuleService.SecondNeeds));
        (await ruleService.UpdateAsync(fixedRule.Id, Input(bills.Id, AllotmentRuleKind.Needs), token)).Should().Be(ChangeResult.Refused(AllotmentRuleService.SecondNeeds));

        // The rule itself is changed without tripping over itself, and another plot takes one of its own.
        await ruleService.UpdateAsync(needs.Id, Input(bills.Id, AllotmentRuleKind.Needs) with { UntilMonth = new Month(2028, 1) }, token);
        await ruleService.UpdateAsync(fixedRule.Id, Input(food.Id, AllotmentRuleKind.Needs), token);

        var rules = await ruleService.GetPoolRulesAsync(pool.Id, token);
        rules.Select(rule => (rule.Plot?.Id, rule.Formula)).Should().Equal(
            (bills.Id, new RuleFormula(AllotmentRuleKind.Needs, null, null, _january, new Month(2028, 1))),
            (food.Id, new RuleFormula(AllotmentRuleKind.Needs, null, null, _january, null)));
    }

    [Fact]
    public async Task ADeletedRule_IsGone()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plot = await services.GetRequiredService<PlotService>().CreateAsync(pool.Id, "Bills", token);
        var ruleService = services.GetRequiredService<AllotmentRuleService>();
        var rule = await ruleService.CreateAsync(pool.Id, Input(plot.Id, AllotmentRuleKind.Target), token);

        await ruleService.DeleteAsync(rule.Id, token);

        (await ruleService.GetPoolRulesAsync(pool.Id, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task ARuleIntoAnotherPool_NeedsTheRightToChangeBoth_AndIsChangedWhereItsMoneyComesFrom()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await using var friendDisposal = friendServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        // The owner has the home and is an editor of the friend's pool; the friend sees nothing of the home.
        var homePlot = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var home = new Pool { OwnerId = owner.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        home.Plots.Add(homePlot);

        var friendsPlot = new Plot { Name = "Flat", StartsOn = _january, CreatedAt = _now };
        var friends = new Pool { OwnerId = friend.Id, Name = "The friend's", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        friends.Plots.Add(friendsPlot);
        friends.Members.Add(new PoolMember { UserId = owner.Id, Role = PoolRole.Editor, AddedAt = _now });

        await using (var context = database.CreateContext())
        {
            context.AddRange(home, friends);
            await context.SaveChangesAsync(token);
        }

        var ownerRules = ownerServices.GetRequiredService<AllotmentRuleService>();
        var friendRules = friendServices.GetRequiredService<AllotmentRuleService>();
        var fixedInput = Input(friendsPlot.Id, AllotmentRuleKind.Fixed) with { Amount = 100m, Currency = "GBP" };
        var rule = await ownerRules.CreateAsync(home.Id, fixedInput, token);

        // The friend sees the rule on the pool and the plot it gives to, without the pool it takes from and
        // without what it gives by: of a pool the friend has no access to, only what arrives is the friend's.
        var forFriend = (await friendRules.GetPoolRulesAsync(friends.Id, token)).Should().ContainSingle().Subject;
        forFriend.From.Should().BeNull();
        forFriend.Formula.Should().BeNull();
        forFriend.TakesFrom(home.Id).Should().BeFalse();
        forFriend.Plot!.Name.Should().Be("Flat");
        forFriend.To!.Name.Should().Be("The friend's");
        (await friendRules.GetPlotRulesAsync(friendsPlot.Id, token)).Should().ContainSingle();
        (await friendRules.GetPoolRulesAsync(home.Id, token)).Should().BeEmpty();
        (await friendRules.GetPlotRulesAsync(homePlot.Id, token)).Should().BeEmpty();

        // The friend changes nothing of it, and takes nothing from the home or into it.
        (await friendRules.UpdateAsync(rule.Id, fixedInput with { Amount = 1m }, token)).Should().Be(ChangeResult.Gone);
        (await friendRules.DeleteAsync(rule.Id, token)).Should().Be(ChangeResult.Gone);
        (await friendRules.CreateAsync(home.Id, fixedInput, token)).Should().Be(ChangeResult.Gone);
        (await friendRules.CreateAsync(friends.Id, Input(homePlot.Id, AllotmentRuleKind.Target), token)).Should().Be(ChangeResult.Gone);

        var strangerRules = strangerServices.GetRequiredService<AllotmentRuleService>();
        (await strangerRules.GetPoolRulesAsync(home.Id, token)).Should().BeEmpty();
        (await strangerRules.GetPlotRulesAsync(friendsPlot.Id, token)).Should().BeEmpty();

        var forOwner = (await ownerRules.GetPoolRulesAsync(home.Id, token)).Should().ContainSingle().Subject;
        forOwner.Formula!.Amount.Should().Be(new Money(100m, "GBP"));
        forOwner.From!.Name.Should().Be("Home");
        forOwner.To!.Name.Should().Be("The friend's");
    }

    [Fact]
    public async Task AnUpdate_DoesNotMoveARuleToAPlotTheUserMayNotChange()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await using var friendDisposal = friendServices;

        var homePlot = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var home = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        home.Plots.Add(homePlot);

        var viewedPlot = new Plot { Name = "Only to look at", StartsOn = _january, CreatedAt = _now };
        var viewed = new Pool { OwnerId = friend.Id, Name = "The friend's", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        viewed.Plots.Add(viewedPlot);
        viewed.Members.Add(new PoolMember { UserId = user.Id, Role = PoolRole.Viewer, AddedAt = _now });

        await using (var context = database.CreateContext())
        {
            context.AddRange(home, viewed);
            await context.SaveChangesAsync(token);
        }

        var ruleService = services.GetRequiredService<AllotmentRuleService>();
        var rule = await ruleService.CreateAsync(home.Id, Input(homePlot.Id, AllotmentRuleKind.Target), token);

        (await ruleService.UpdateAsync(rule.Id, Input(viewedPlot.Id, AllotmentRuleKind.Target), token)).Should().Be(ChangeResult.Gone);
        (await ruleService.CreateAsync(home.Id, Input(viewedPlot.Id, AllotmentRuleKind.Target), token)).Should().Be(ChangeResult.Gone);

        (await ruleService.GetPoolRulesAsync(home.Id, token)).Should().ContainSingle().Which.Plot!.Id.Should().Be(homePlot.Id);
    }

    [Fact]
    public async Task ARuleToAPlotOfAPoolTheUserLostAccessTo_ComesWithoutThePlot_AndKeepsItWhenItIsChanged()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await using var friendDisposal = friendServices;

        var homePlot = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var home = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        home.Plots.Add(homePlot);

        var friendsPlot = new Plot { Name = "Flat", StartsOn = _january, CreatedAt = _now };
        var friends = new Pool { OwnerId = friend.Id, Name = "The friend's", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        friends.Plots.Add(friendsPlot);
        friends.Members.Add(new PoolMember { UserId = user.Id, Role = PoolRole.Editor, AddedAt = _now });

        await using (var context = database.CreateContext())
        {
            context.AddRange(home, friends);
            await context.SaveChangesAsync(token);
        }

        var ruleService = services.GetRequiredService<AllotmentRuleService>();
        var rule = await database.MadeAllotmentRuleAsync(ruleService.CreateAsync(home.Id, Input(friendsPlot.Id, AllotmentRuleKind.Fixed) with { Amount = 100m, Currency = "GBP" }, token), token);

        // The friend takes the user out of the pool: the rule stays, and gives to a plot the user no longer sees.
        await using (var context = database.CreateContext())
        {
            await context.PoolMembers.Where(member => member.PoolId == friends.Id && member.UserId == user.Id).ExecuteDeleteAsync(token);
        }

        var handed = (await ruleService.GetPoolRulesAsync(home.Id, token)).Should().ContainSingle().Subject;
        handed.Plot.Should().BeNull();
        handed.To.Should().BeNull();
        handed.Formula!.Amount.Should().Be(new Money(100m, "GBP"), "the rule is the user's own, and so is what it gives by");

        // With no plot named the rule keeps the one it has. A new rule names its plot.
        await ruleService.UpdateAsync(rule.Id, new AllotmentRuleInput { PlotId = null, Kind = AllotmentRuleKind.Fixed, Amount = 80m, Currency = "GBP", FromMonth = _january }, token);
        var unnamed = () => ruleService.CreateAsync(home.Id, new AllotmentRuleInput { PlotId = null, Kind = AllotmentRuleKind.Target, FromMonth = _january }, token);

        await unnamed.Should().ThrowAsync<ArgumentException>();

        await using var check = database.CreateContext();
        var stored = await check.AllotmentRules.AsNoTracking().SingleAsync(found => found.Id == rule.Id, token);
        (stored.PlotId, stored.Amount).Should().Be((friendsPlot.Id, 80m));
        (await friendServices.GetRequiredService<AllotmentRuleService>().GetPlotRulesAsync(friendsPlot.Id, token)).Should().ContainSingle().Which.Formula.Should().BeNull();
    }

    // The check finds no such rule, and the write meets the one another window stored meanwhile: the index
    // that allows a plot one refuses it, and the answer is the sentence and no error (D55).
    [Fact]
    public async Task ASecondNeedsRule_StoredBetweenTheCheckAndTheWrite_IsRefusedWithTheSentence()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var pool = await otherWindow.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var bills = await otherWindow.GetRequiredService<PlotService>().CreateAsync(pool.Id, "Bills", token);
        var otherRules = otherWindow.GetRequiredService<AllotmentRuleService>();

        var meanwhile = new BeforeCommand(BeforeCommand.InsertsInto("AllotmentRules"), () => otherRules.CreateAsync(pool.Id, Input(bills.Id, AllotmentRuleKind.Needs), token));
        await using var services = database.CreateServicesFor(user, meanwhile);
        var notices = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += _ => notices++;

        var second = await services.GetRequiredService<AllotmentRuleService>().CreateAsync(pool.Id, Input(bills.Id, AllotmentRuleKind.Needs), token);

        meanwhile.Matches.Should().Be(1);
        second.Should().Be(ChangeResult.Refused(AllotmentRuleService.SecondNeeds));
        notices.Should().Be(0, "a change that was refused tells nobody");
        (await otherRules.GetPoolRulesAsync(pool.Id, token)).Should().ContainSingle();
    }

    [Fact]
    public async Task ARuleChangedIntoASecondNeedsRule_StoredBetweenTheCheckAndTheWrite_IsRefused_AndStaysAsItWas()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var pool = await otherWindow.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var bills = await otherWindow.GetRequiredService<PlotService>().CreateAsync(pool.Id, "Bills", token);
        var otherRules = otherWindow.GetRequiredService<AllotmentRuleService>();
        var fixedRule = await otherRules.CreateAsync(pool.Id, Input(bills.Id, AllotmentRuleKind.Fixed) with { Amount = 10m, Currency = "GBP" }, token);

        var meanwhile = new BeforeCommand(BeforeCommand.Updates("AllotmentRules"), () => otherRules.CreateAsync(pool.Id, Input(bills.Id, AllotmentRuleKind.Needs), token));
        await using var services = database.CreateServicesFor(user, meanwhile);

        var changed = await services.GetRequiredService<AllotmentRuleService>().UpdateAsync(fixedRule.Id, Input(bills.Id, AllotmentRuleKind.Needs), token);

        meanwhile.Matches.Should().Be(1);
        changed.Should().Be(ChangeResult.Refused(AllotmentRuleService.SecondNeeds));
        await using var context = database.CreateContext();

        var stored = await context.AllotmentRules.Where(rule => rule.PoolId == pool.MadeId).OrderBy(rule => rule.Position).Select(rule => rule.Kind).ToListAsync(token);
        stored.Should().Equal(AllotmentRuleKind.Fixed, AllotmentRuleKind.Needs);
    }

    private static AllotmentRuleInput Input(int plotId, AllotmentRuleKind kind) => new() { PlotId = plotId, Kind = kind, FromMonth = _january };
}