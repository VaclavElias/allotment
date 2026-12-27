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
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plotService = services.GetRequiredService<PlotService>();
        var bills = (await plotService.CreateAsync(pool.Id, "Bills", token))!;
        var holiday = (await plotService.CreateAsync(pool.Id, "Holiday", token))!;
        var ruleService = services.GetRequiredService<AllotmentRuleService>();
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Plan) ? 1 : 0;

        // What a kind has no use for is left out of what is stored, whatever the input holds.
        await ruleService.CreateAsync(pool.Id, Input(bills.Id, AllotmentRuleKind.Needs) with { Amount = 5m, Currency = "GBP", Percentage = 5m }, token);
        await ruleService.CreateAsync(pool.Id, Input(holiday.Id, AllotmentRuleKind.Fixed) with { Amount = 50.456m, Currency = "EUR", Percentage = 5m }, token);
        await ruleService.CreateAsync(pool.Id, Input(holiday.Id, AllotmentRuleKind.Percentage) with { Percentage = 12.5m, Amount = 5m, UntilMonth = new Month(2027, 12) }, token);
        var last = await ruleService.CreateAsync(pool.Id, Input(holiday.Id, AllotmentRuleKind.Target), token);

        last.Should().NotBeNull();
        changes.Should().Be(4);

        var rules = await ruleService.GetPoolRulesAsync(pool.Id, token);

        rules.Select(rule => (rule.PlotId, rule.Kind, rule.Amount, rule.Currency, rule.Percentage, rule.FromMonth, rule.UntilMonth)).Should().Equal(
            (bills.Id, AllotmentRuleKind.Needs, null, null, null, _january, null),
            (holiday.Id, AllotmentRuleKind.Fixed, 50.46m, "EUR", null, _january, null),
            (holiday.Id, AllotmentRuleKind.Percentage, null, null, 12.5m, _january, new Month(2027, 12)),
            (holiday.Id, AllotmentRuleKind.Target, null, null, null, _january, null));
        rules.Select(rule => rule.Position).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        rules.Should().OnlyContain(rule => rule.Pool != null && rule.Plot != null && rule.Plot.Pool != null);

        (await ruleService.GetPlotRulesAsync(holiday.Id, token)).Should().HaveCount(3);
        (await ruleService.GetPlotRulesAsync(bills.Id, token)).Should().ContainSingle();
    }

    [Fact]
    public async Task WhatARuleCannotBe_IsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plot = (await services.GetRequiredService<PlotService>().CreateAsync(pool.Id, "Bills", token))!;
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
            Input(plot.Id, AllotmentRuleKind.Target) with { UntilMonth = new Month(2026, 12) },
            Input(plot.Id, (AllotmentRuleKind)99)
        ];

        foreach (var input in refused)
        {
            var act = () => ruleService.CreateAsync(pool.Id, input, token);

            await act.Should().ThrowAsync<ArgumentException>(input.ToString());
        }

        (await ruleService.GetPoolRulesAsync(pool.Id, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task APlot_HasOneRuleForWhatItsCommitmentsNeed()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plotService = services.GetRequiredService<PlotService>();
        var bills = (await plotService.CreateAsync(pool.Id, "Bills", token))!;
        var food = (await plotService.CreateAsync(pool.Id, "Food", token))!;
        var ruleService = services.GetRequiredService<AllotmentRuleService>();
        var needs = (await ruleService.CreateAsync(pool.Id, Input(bills.Id, AllotmentRuleKind.Needs), token))!;
        var fixedRule = (await ruleService.CreateAsync(pool.Id, Input(food.Id, AllotmentRuleKind.Fixed) with { Amount = 10m, Currency = "GBP" }, token))!;

        var second = () => ruleService.CreateAsync(pool.Id, Input(bills.Id, AllotmentRuleKind.Needs), token);
        var moved = () => ruleService.UpdateAsync(fixedRule.Id, Input(bills.Id, AllotmentRuleKind.Needs), token);

        await second.Should().ThrowAsync<ArgumentException>();
        await moved.Should().ThrowAsync<ArgumentException>();

        // The rule itself is changed without tripping over itself, and another plot takes one of its own.
        await ruleService.UpdateAsync(needs.Id, Input(bills.Id, AllotmentRuleKind.Needs) with { UntilMonth = new Month(2028, 1) }, token);
        await ruleService.UpdateAsync(fixedRule.Id, Input(food.Id, AllotmentRuleKind.Needs), token);

        var rules = await ruleService.GetPoolRulesAsync(pool.Id, token);
        rules.Select(rule => (rule.PlotId, rule.Kind, rule.Amount, rule.UntilMonth)).Should().Equal(
            (bills.Id, AllotmentRuleKind.Needs, null, new Month(2028, 1)),
            (food.Id, AllotmentRuleKind.Needs, null, null));
    }

    [Fact]
    public async Task ADeletedRule_IsGone()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plot = (await services.GetRequiredService<PlotService>().CreateAsync(pool.Id, "Bills", token))!;
        var ruleService = services.GetRequiredService<AllotmentRuleService>();
        var rule = (await ruleService.CreateAsync(pool.Id, Input(plot.Id, AllotmentRuleKind.Target), token))!;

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
        var rule = (await ownerRules.CreateAsync(home.Id, fixedInput, token))!;

        // The friend sees the rule on the pool and the plot it gives to, without the pool it takes from.
        var forFriend = (await friendRules.GetPoolRulesAsync(friends.Id, token)).Should().ContainSingle().Subject;
        forFriend.PoolId.Should().Be(home.Id);
        forFriend.Pool.Should().BeNull();
        forFriend.Plot!.Name.Should().Be("Flat");
        (await friendRules.GetPlotRulesAsync(friendsPlot.Id, token)).Should().ContainSingle();
        (await friendRules.GetPoolRulesAsync(home.Id, token)).Should().BeEmpty();
        (await friendRules.GetPlotRulesAsync(homePlot.Id, token)).Should().BeEmpty();

        // The friend changes nothing of it, and takes nothing from the home or into it.
        await friendRules.UpdateAsync(rule.Id, fixedInput with { Amount = 1m }, token);
        await friendRules.DeleteAsync(rule.Id, token);
        (await friendRules.CreateAsync(home.Id, fixedInput, token)).Should().BeNull();
        (await friendRules.CreateAsync(friends.Id, Input(homePlot.Id, AllotmentRuleKind.Target), token)).Should().BeNull();

        var strangerRules = strangerServices.GetRequiredService<AllotmentRuleService>();
        (await strangerRules.GetPoolRulesAsync(home.Id, token)).Should().BeEmpty();
        (await strangerRules.GetPlotRulesAsync(friendsPlot.Id, token)).Should().BeEmpty();

        var forOwner = (await ownerRules.GetPoolRulesAsync(home.Id, token)).Should().ContainSingle().Subject;
        forOwner.Amount.Should().Be(100m);
        forOwner.Pool!.Name.Should().Be("Home");
        forOwner.Plot!.Pool!.Name.Should().Be("The friend's");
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
        var rule = (await ruleService.CreateAsync(home.Id, Input(homePlot.Id, AllotmentRuleKind.Target), token))!;

        await ruleService.UpdateAsync(rule.Id, Input(viewedPlot.Id, AllotmentRuleKind.Target), token);
        (await ruleService.CreateAsync(home.Id, Input(viewedPlot.Id, AllotmentRuleKind.Target), token)).Should().BeNull();

        (await ruleService.GetPoolRulesAsync(home.Id, token)).Should().ContainSingle().Which.PlotId.Should().Be(homePlot.Id);
    }

    private static AllotmentRuleInput Input(int plotId, AllotmentRuleKind kind) => new() { PlotId = plotId, Kind = kind, FromMonth = _january };
}