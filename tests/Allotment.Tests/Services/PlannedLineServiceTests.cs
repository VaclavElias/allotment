namespace Allotment.Tests.Services;

public class PlannedLineServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public async Task AnIncome_IsCreatedWithItsNameTrimmedAndItsAmountRounded_AndListedForItsPool()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var lineService = services.GetRequiredService<PlannedLineService>();
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Plan) ? 1 : 0;

        var salary = await lineService.CreateAsync(pool.Id, PlannedLineKind.Income, Input("  Salary  ", 2400.456m, new DateOnly(2027, 1, 25)), token);

        salary.Should().NotBeNull();
        changes.Should().Be(1);

        var listed = await lineService.GetPoolLinesAsync(pool.Id, token);
        var stored = listed.Should().ContainSingle().Subject;
        stored.Name.Should().Be("Salary");
        stored.Kind.Should().Be(PlannedLineKind.Income);
        stored.Amount.Amount.Should().Be(2400.46m);
        stored.Amount.Currency.Should().Be("GBP");
        stored.Schedule.StartsOn.Should().Be(new DateOnly(2027, 1, 25));
        stored.Schedule.IntervalMonths.Should().Be(1);
        stored.Schedule.EndsOn.Should().BeNull();
        stored.Parts.Should().BeEmpty();
    }

    [Fact]
    public async Task ACommitment_IsSharedByParts_AndTheSharesAddUpToItsAmount()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plotService = services.GetRequiredService<PlotService>();
        var bills = await plotService.CreateAsync(pool.Id, "Bills", token);
        var office = await plotService.CreateAsync(pool.Id, "Office", token);
        var lineService = services.GetRequiredService<PlannedLineService>();

        await lineService.CreateAsync(pool.Id, PlannedLineKind.Commitment, Input("Energy", 100m, new DateOnly(2027, 1, 12), shares: [new(bills.Id, 2), new(office.Id, 1)]), token);

        var line = (await lineService.GetPoolLinesAsync(pool.Id, token)).Should().ContainSingle().Subject;
        line.Parts.Select(part => (part.PlotId, part.Parts, part.Amount)).Should().Equal((bills.Id, 2m, 66.67m), (office.Id, 1m, 33.33m));
        line.Parts.Select(part => part.Plot.Name).Should().Equal("Bills", "Office");
        line.HasPartElsewhere.Should().BeFalse();

        var ofThePlot = (await lineService.GetPlotLinesAsync(office.Id, token)).Should().ContainSingle().Subject;
        ofThePlot.PartOf(office.Id).Should().Be(new Money(33.33m, "GBP"));
        (await lineService.GetPlotLinesAsync(bills.Id, token)).Should().ContainSingle();
    }

    [Fact]
    public async Task WhatALineCannotBe_IsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plot = await services.GetRequiredService<PlotService>().CreateAsync(pool.Id, "Bills", token);
        var lineService = services.GetRequiredService<PlannedLineService>();
        var day = new DateOnly(2027, 1, 12);
        PlannedShareInput[] oneShare = [new(plot.Id)];

        (PlannedLineKind Kind, PlannedLineInput Input)[] refused =
        [
            (PlannedLineKind.Income, Input("  ", 10m, day)),
            (PlannedLineKind.Income, Input("Nothing", 0m, day)),
            (PlannedLineKind.Income, Input("Unknown currency", 10m, day) with { Currency = "XXX" }),
            (PlannedLineKind.Income, Input("Backwards", 10m, day) with { EndsOn = day.AddDays(-1) }),
            (PlannedLineKind.Income, Input("Negative interval", 10m, day, interval: -1)),
            (PlannedLineKind.Income, Input("Too long", 10m, day, interval: PlannedLineService.MaxIntervalMonths + 1)),
            (PlannedLineKind.Income, Input("An income with a share", 10m, day, shares: oneShare)),
            (PlannedLineKind.Commitment, Input("A commitment with none", 10m, day)),
            (PlannedLineKind.Commitment, Input("No parts", 10m, day, shares: [new(plot.Id, 0)])),
            (PlannedLineKind.Commitment, Input("The same plot twice", 10m, day, shares: [new(plot.Id), new(plot.Id, 2)]))
        ];

        foreach (var (kind, input) in refused)
        {
            var result = await lineService.CreateAsync(pool.Id, kind, input, token);

            result.Outcome.Should().Be(ChangeOutcome.Refused, input.Name);
            result.Refusal.Should().NotBeNullOrWhiteSpace("a refusal says what is wrong");
        }

        (await lineService.GetPoolLinesAsync(pool.Id, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task AnUpdate_ChangesTheLineAndItsShares()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plotService = services.GetRequiredService<PlotService>();
        var bills = await plotService.CreateAsync(pool.Id, "Bills", token);
        var office = await plotService.CreateAsync(pool.Id, "Office", token);
        var food = await plotService.CreateAsync(pool.Id, "Food", token);
        var lineService = services.GetRequiredService<PlannedLineService>();
        var line = await database.MadeLineAsync(lineService.CreateAsync(pool.Id, PlannedLineKind.Commitment, Input("Energy", 100m, new DateOnly(2027, 1, 12), shares: [new(bills.Id, 2), new(office.Id, 1)]), token), token);

        var changed = Input(" Gas and electricity ", 90m, new DateOnly(2027, 2, 1), interval: 3, shares: [new(office.Id, 1), new(food.Id, 1)]) with { Currency = "EUR", EndsOn = new DateOnly(2027, 12, 31) };
        (await lineService.UpdateAsync(line.Id, changed, line.Version, token)).Should().Be(ChangeResult.Stored);

        var stored = (await lineService.GetPoolLinesAsync(pool.Id, token)).Should().ContainSingle().Subject;
        stored.Name.Should().Be("Gas and electricity");
        stored.Amount.Amount.Should().Be(90m);
        stored.Amount.Currency.Should().Be("EUR");
        stored.Schedule.StartsOn.Should().Be(new DateOnly(2027, 2, 1));
        stored.Schedule.IntervalMonths.Should().Be(3);
        stored.Schedule.EndsOn.Should().Be(new DateOnly(2027, 12, 31));
        stored.Parts.Select(part => (part.PlotId, part.Amount)).Should().BeEquivalentTo([(office.Id, 45m), (food.Id, 45m)]);
    }

    [Fact]
    public async Task AChangeFromADate_EndsTheLineBeforeItNextFalls_AndBeginsACopyWithTheNewAmount()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plot = await services.GetRequiredService<PlotService>().CreateAsync(pool.Id, "Rent", token);
        var lineService = services.GetRequiredService<PlannedLineService>();
        var line = await lineService.CreateAsync(pool.Id, PlannedLineKind.Commitment, Input("Rent", 900m, new DateOnly(2027, 1, 5), shares: [new(plot.Id)]) with { EndsOn = new DateOnly(2028, 12, 31) }, token);

        await lineService.ChangeFromAsync(line.Id, new DateOnly(2027, 6, 10), 950m, token);

        var lines = (await lineService.GetPoolLinesAsync(pool.Id, token)).OrderBy(stored => stored.Schedule.StartsOn).ToList();
        lines.Should().HaveCount(2);

        lines[0].Id.Should().Be(line.Id);
        lines[0].Amount.Amount.Should().Be(900m);
        lines[0].Schedule.EndsOn.Should().Be(new DateOnly(2027, 7, 4), "the 5th of June is before the date, so the line next falls in July");

        lines[1].Name.Should().Be("Rent");
        lines[1].Amount.Amount.Should().Be(950m);
        lines[1].Schedule.StartsOn.Should().Be(new DateOnly(2027, 7, 5));
        lines[1].Schedule.IntervalMonths.Should().Be(1);
        lines[1].Schedule.EndsOn.Should().Be(new DateOnly(2028, 12, 31));
        lines[1].Parts.Should().ContainSingle().Which.PlotId.Should().Be(plot.Id);
    }

    [Fact]
    public async Task AChangeFromADate_OfALineThatHasNotFallenYet_OnlyChangesItsAmount_AndOfOneThatFallsNoMore_Nothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var lineService = services.GetRequiredService<PlannedLineService>();
        var salary = await lineService.CreateAsync(pool.Id, PlannedLineKind.Income, Input("Salary", 2400m, new DateOnly(2027, 3, 25)), token);
        var bonus = await lineService.CreateAsync(pool.Id, PlannedLineKind.Income, Input("Bonus", 500m, new DateOnly(2027, 3, 25), interval: 0), token);

        await lineService.ChangeFromAsync(salary.Id, new DateOnly(2027, 1, 1), 2500m, token);
        await lineService.ChangeFromAsync(bonus.Id, new DateOnly(2027, 3, 26), 600m, token);

        var lines = await lineService.GetPoolLinesAsync(pool.Id, token);
        lines.Should().HaveCount(2);
        lines.Single(line => line.Id == salary.Id).Amount.Amount.Should().Be(2500m);
        lines.Single(line => line.Id == salary.Id).Schedule.EndsOn.Should().BeNull();
        lines.Single(line => line.Id == bonus.Id).Amount.Amount.Should().Be(500m);
    }

    [Fact]
    public async Task ADeletedLine_IsGoneWithItsShares()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plot = await services.GetRequiredService<PlotService>().CreateAsync(pool.Id, "Rent", token);
        var lineService = services.GetRequiredService<PlannedLineService>();
        var line = await database.MadeLineAsync(lineService.CreateAsync(pool.Id, PlannedLineKind.Commitment, Input("Rent", 900m, new DateOnly(2027, 1, 5), shares: [new(plot.Id)]), token), token);

        await lineService.DeleteAsync(line.Id, token);

        (await lineService.GetPoolLinesAsync(pool.Id, token)).Should().BeEmpty();

        await using var context = database.CreateContext();

        (await context.PlannedLineShares.AnyAsync(share => share.PlannedLineId == line.Id, token)).Should().BeFalse();
    }

    [Fact]
    public async Task ACommitmentSharedWithAnotherPool_ShowsItsMembersOnlyTheirOwnShare_AndIsChangedOnlyFromItsOwnPool()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await using var friendDisposal = friendServices;

        // The owner has the home and is an editor of the friend's pool, so a share may go there (D33).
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

        var ownerLines = ownerServices.GetRequiredService<PlannedLineService>();
        var friendLines = friendServices.GetRequiredService<PlannedLineService>();
        var line = await database.MadeLineAsync(ownerLines.CreateAsync(home.Id, PlannedLineKind.Commitment, Input("Energy", 90m, new DateOnly(2027, 1, 12), shares: [new(homePlot.Id, 2), new(friendsPlot.Id, 1)]), token), token);

        var forFriend = (await friendLines.GetPoolLinesAsync(friends.Id, token)).Should().ContainSingle().Subject;
        forFriend.Pool.Should().BeNull("the friend has no access to the home, so its line comes with no pool");
        forFriend.Parts.Should().ContainSingle().Which.Amount.Should().Be(30m);
        forFriend.Amount.Should().Be(new Money(30m, "GBP"), "of such a line the friend is handed the part of the friend's plots, and not the whole");
        forFriend.HasPartElsewhere.Should().BeTrue();
        forFriend.IsOf(friends.Id).Should().BeFalse();
        (await friendLines.GetPoolLinesAsync(home.Id, token)).Should().BeEmpty("the friend does not see the home");
        (await friendLines.GetPlotLinesAsync(homePlot.Id, token)).Should().BeEmpty();

        (await friendLines.UpdateAsync(line.Id, Input("Taken over", 1m, new DateOnly(2027, 1, 12), shares: [new(friendsPlot.Id)]), line.Version, token)).Should().Be(ChangeResult.Gone);
        (await friendLines.ChangeFromAsync(line.Id, new DateOnly(2027, 6, 1), 1m, token)).Should().Be(ChangeResult.Gone);
        (await friendLines.DeleteAsync(line.Id, token)).Should().Be(ChangeResult.Gone);

        // The friend may not put a share into the home, which is not theirs to change.
        (await friendLines.CreateAsync(friends.Id, PlannedLineKind.Commitment, Input("Reaching in", 10m, new DateOnly(2027, 1, 12), shares: [new(homePlot.Id)]), token)).Should().Be(ChangeResult.Gone);
        (await friendLines.CreateAsync(home.Id, PlannedLineKind.Income, Input("Not theirs", 10m, new DateOnly(2027, 1, 12)), token)).Should().Be(ChangeResult.Gone);

        var forOwner = (await ownerLines.GetPoolLinesAsync(home.Id, token)).Should().ContainSingle().Subject;
        forOwner.Name.Should().Be("Energy");
        forOwner.Amount.Amount.Should().Be(90m);
        forOwner.Parts.Select(part => part.Amount).Should().Equal(60m, 30m);
    }

    [Fact]
    public async Task AnUpdate_LeavesTheSharesInPlotsTheUserMayNotChange_AndRefusesAnotherDivisionOfSuchALine()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (editorServices, editor) = await database.CreateServicesForNewUserAsync(token);
        await using var editorDisposal = editorServices;

        var sharedPlot = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var shared = new Pool { OwnerId = owner.Id, Name = "Shared", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        shared.Plots.Add(sharedPlot);
        shared.Members.Add(new PoolMember { UserId = editor.Id, Role = PoolRole.Editor, AddedAt = _now });

        var privatePlot = new Plot { Name = "Office", StartsOn = _january, CreatedAt = _now };
        var privatePool = new Pool { OwnerId = owner.Id, Name = "Private", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        privatePool.Plots.Add(privatePlot);

        await using (var context = database.CreateContext())
        {
            context.AddRange(shared, privatePool);
            await context.SaveChangesAsync(token);
        }

        var line = await database.MadeLineAsync(ownerServices.GetRequiredService<PlannedLineService>().CreateAsync(shared.Id, PlannedLineKind.Commitment, Input("Energy", 100m, new DateOnly(2027, 1, 12), shares: [new(sharedPlot.Id, 1), new(privatePlot.Id, 1)]), token), token);

        var editorLines = editorServices.GetRequiredService<PlannedLineService>();
        var forEditor = (await editorLines.GetPoolLinesAsync(shared.Id, token)).Should().ContainSingle().Subject;
        forEditor.Parts.Should().ContainSingle().Which.Amount.Should().Be(50m);
        forEditor.Amount.Should().Be(new Money(100m, "GBP"), "the line is of a pool the editor has access to, so it comes whole");
        forEditor.HasPartElsewhere.Should().BeTrue("which a page says before the editor tries to divide the line anew");

        // Another weight for the plot the editor sees would move the part of the one they do not (D66).
        (await editorLines.UpdateAsync(line.Id, Input("Energy", 120m, new DateOnly(2027, 1, 12), shares: [new(sharedPlot.Id, 3)]), line.Version, token)).Should().Be(ChangeResult.Refused(ExplainingService.DivisionIsNotYours));

        (await editorLines.UpdateAsync(line.Id, Input("Energy", 120m, new DateOnly(2027, 1, 12), shares: [new(sharedPlot.Id, 1)]), line.Version, token)).Should().Be(ChangeResult.Stored);

        var forOwner = (await ownerServices.GetRequiredService<PlannedLineService>().GetPoolLinesAsync(shared.Id, token)).Should().ContainSingle().Subject;
        forOwner.Amount.Amount.Should().Be(120m);
        forOwner.Parts.Select(part => (part.PlotId, part.Parts, part.Amount)).Should().BeEquivalentTo([(sharedPlot.Id, 1m, 60m), (privatePlot.Id, 1m, 60m)]);
    }

    [Fact]
    public async Task TheCountsBeforeADelete_SayWhatGoesWithAPoolAndWithAPlot()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var bills = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var food = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var home = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        home.Plots.AddRange([bills, food]);

        var office = new Plot { Name = "Office", StartsOn = _january, CreatedAt = _now };
        var work = new Pool { OwnerId = user.Id, Name = "Work", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        work.Plots.Add(office);

        home.Lines.Add(new PlannedLine { Kind = PlannedLineKind.Income, Name = "Salary", Amount = 2400m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 25), IntervalMonths = 1, CreatedAt = _now });
        home.Lines.Add(Commitment("From bills alone", bills));
        home.Lines.Add(Commitment("From bills and the office", bills, office));
        work.Lines.Add(Commitment("The work's, from bills alone", bills));
        work.Lines.Add(Commitment("The work's own", office));
        home.Rules.Add(new AllotmentRule { Plot = bills, Kind = AllotmentRuleKind.Needs, FromMonth = _january });
        home.Rules.Add(new AllotmentRule { Plot = office, Kind = AllotmentRuleKind.Fixed, Amount = 20m, Currency = "GBP", FromMonth = _january });
        work.Rules.Add(new AllotmentRule { Plot = food, Kind = AllotmentRuleKind.Fixed, Amount = 30m, Currency = "GBP", FromMonth = _january });

        await using (var context = database.CreateContext())
        {
            context.AddRange(home, work);
            await context.SaveChangesAsync(token);
        }

        (await services.GetRequiredService<PoolService>().GetDeletionCountsAsync(home.Id, token)).Should().Be(new DeletionCounts(2, 4, 3));
        (await services.GetRequiredService<PlotService>().GetDeletionCountsAsync(bills.Id, token)).Should().Be(new DeletionCounts(1, 2, 1));
        (await services.GetRequiredService<PlotService>().GetDeletionCountsAsync(food.Id, token)).Should().Be(new DeletionCounts(1, 0, 1));
        (await strangerServices.GetRequiredService<PoolService>().GetDeletionCountsAsync(home.Id, token)).Should().BeNull();
        (await strangerServices.GetRequiredService<PlotService>().GetDeletionCountsAsync(bills.Id, token)).Should().BeNull();
    }

    [Fact]
    public async Task ThePlotsAShareCanGoInto_AreThoseOfThePoolsTheUserMayChange_PoolByPool()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await using var friendDisposal = friendServices;

        var poolService = services.GetRequiredService<PoolService>();
        var plotService = services.GetRequiredService<PlotService>();
        var home = await poolService.CreateAsync("Home", "GBP", token);
        var work = await poolService.CreateAsync("Work", "GBP", token);
        await plotService.CreateAsync(work.Id, "Office", token);
        await plotService.CreateAsync(home.Id, "Rent", token);
        await plotService.CreateAsync(home.Id, "Food", token);

        var viewed = new Pool { OwnerId = friend.Id, Name = "Only to look at", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        viewed.Plots.Add(new Plot { Name = "Not offered", StartsOn = _january, CreatedAt = _now });
        viewed.Members.Add(new PoolMember { UserId = user.Id, Role = PoolRole.Viewer, AddedAt = _now });

        await using (var context = database.CreateContext())
        {
            context.Add(viewed);
            await context.SaveChangesAsync(token);
        }

        var plots = await plotService.GetEditablePlotsAsync(token);

        plots.Select(plot => $"{plot.PoolName}: {plot.Name}").Should().Equal("Home: Rent", "Home: Food", "Work: Office");
        plots.Should().OnlyContain(plot => plot.CanEdit);
    }

    private static PlannedLineInput Input(string name, decimal amount, DateOnly startsOn, int interval = 1, IReadOnlyList<PlannedShareInput>? shares = null) => new()
    {
        Name = name,
        Amount = amount,
        Currency = "GBP",
        StartsOn = startsOn,
        IntervalMonths = interval,
        Shares = shares ?? []
    };

    private static PlannedLine Commitment(string name, params Plot[] plots)
    {
        var line = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = name, Amount = 90m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 12), IntervalMonths = 1, CreatedAt = _now };
        line.Shares.AddRange(plots.Select(plot => new PlannedLineShare { Plot = plot }));

        return line;
    }
}