namespace Allotment.Tests.Services;

public class PlotServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public async Task ACreatedPlot_HasItsNameTrimmed_IsLastInItsPool_AndStartsNoEarlierThanThePool()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var poolService = services.GetRequiredService<PoolService>();
        var plotService = services.GetRequiredService<PlotService>();
        var pool = await poolService.CreateAsync("Home", "GBP", token);
        var later = Month.Of(DateOnly.FromDateTime(DateTime.UtcNow)).AddMonths(6);
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Plots) ? 1 : 0;

        var rent = await database.MadePlotAsync(plotService.CreateAsync(pool.Id, "  Rent  ", token), token);
        await poolService.SetOpeningAsync(pool.Id, later, 0m, token);
        var food = await database.MadePlotAsync(plotService.CreateAsync(pool.Id, "Food", token), token);

        rent.Name.Should().Be("Rent");
        rent.StartsOn.Should().Be(Month.Of(DateOnly.FromDateTime(DateTime.UtcNow)));
        food.StartsOn.Should().Be(later);
        food.Position.Should().BeGreaterThan(rent.Position);
        changes.Should().Be(2);

        var loaded = (await plotService.GetAsync(rent.Id, token))!;
        (loaded.PoolName, loaded.Currency, loaded.CanEdit).Should().Be(("Home", "GBP", true));
        loaded.Named.Should().Be(new NamedPlot(rent.Id, pool.Id, "Rent", "Home", loaded.Colour));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AnEmptyName_IsRefused(string name)
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);

        var result = await services.GetRequiredService<PlotService>().CreateAsync(pool.Id, name, token);

        result.Outcome.Should().Be(ChangeOutcome.Refused);
        result.Refusal.Should().NotBeNullOrWhiteSpace("a refusal says what is wrong");
        (await services.GetRequiredService<PoolService>().GetAsync(pool.Id, token))!.Plots.Should().BeEmpty();
    }

    [Fact]
    public async Task APlot_IsRenamedColouredOpenedAndGivenATarget_RoundedToThePoolsCurrency()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plotService = services.GetRequiredService<PlotService>();
        var plot = await plotService.CreateAsync(pool.Id, "Holiday", token);

        await plotService.RenameAsync(plot.Id, " Summer holiday ", token);
        await plotService.SetColourAsync(plot.Id, Colour.Sky, token);
        await plotService.SetOpeningAsync(plot.Id, _january, 150.456m, token);
        await plotService.SetTargetAsync(plot.Id, 1200.004m, _january.AddMonths(6), token);

        var stored = (await plotService.GetAsync(plot.Id, token))!;
        stored.Name.Should().Be("Summer holiday");
        stored.Colour.Should().Be(Colour.Sky);
        stored.StartsOn.Should().Be(_january);
        stored.OpeningBalance.Should().Be(150.46m);
        stored.Target.Should().Be(1200m);
        stored.TargetMonth.Should().Be(_january.AddMonths(6));

        await plotService.SetTargetAsync(plot.Id, null, null, token);

        stored = (await plotService.GetAsync(plot.Id, token))!;
        stored.Target.Should().BeNull();
        stored.TargetMonth.Should().BeNull();
    }

    [Fact]
    public async Task ATarget_HasAnAmountAboveZeroAndAMonth_OrNeither()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plotService = services.GetRequiredService<PlotService>();
        var plot = await plotService.CreateAsync(pool.Id, "Holiday", token);

        // Half a target is a mistake of the code that asks, which no box lets through; an amount that is
        // nothing is what somebody typed, and is answered with a sentence.
        var withoutMonth = () => plotService.SetTargetAsync(plot.Id, 100m, null, token);
        var withoutAmount = () => plotService.SetTargetAsync(plot.Id, null, _january, token);

        await withoutMonth.Should().ThrowAsync<ArgumentException>();
        await withoutAmount.Should().ThrowAsync<ArgumentException>();
        (await plotService.SetTargetAsync(plot.Id, 0m, _january, token)).Outcome.Should().Be(ChangeOutcome.Refused);
        (await plotService.SetTargetAsync(plot.Id, 0.004m, _january, token)).Outcome.Should().Be(ChangeOutcome.Refused, "it is nothing once it is rounded");
        (await plotService.GetAsync(plot.Id, token))!.Target.Should().BeNull();
    }

    [Fact]
    public async Task AnEditorChangesThePlots_AViewerOnlySeesThem_AndAStrangerNeither()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (editorServices, editor) = await database.CreateServicesForNewUserAsync(token);
        await using var editorDisposal = editorServices;
        var (viewerServices, viewer) = await database.CreateServicesForNewUserAsync(token);
        await using var viewerDisposal = viewerServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var plot = new Plot { Name = "Rent", StartsOn = _january, CreatedAt = _now };
        var pool = new Pool { OwnerId = owner.Id, Name = "Shared", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.Add(plot);
        pool.Members.Add(new PoolMember { UserId = editor.Id, Role = PoolRole.Editor, AddedAt = _now });
        pool.Members.Add(new PoolMember { UserId = viewer.Id, Role = PoolRole.Viewer, AddedAt = _now });

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        var editorPlots = editorServices.GetRequiredService<PlotService>();
        var viewerPlots = viewerServices.GetRequiredService<PlotService>();
        var strangerPlots = strangerServices.GetRequiredService<PlotService>();

        (await editorPlots.RenameAsync(plot.Id, "The rent", token)).Should().Be(ChangeResult.Stored);
        (await editorPlots.CreateAsync(pool.Id, "Food", token)).MadeId.Should().NotBeNull();

        (await viewerPlots.RenameAsync(plot.Id, "Viewed", token)).Should().Be(ChangeResult.Gone);
        (await viewerPlots.SetOpeningAsync(plot.Id, _january, 500m, token)).Should().Be(ChangeResult.Gone);
        (await viewerPlots.DeleteAsync(plot.Id, token)).Should().Be(ChangeResult.Gone);
        (await viewerPlots.CreateAsync(pool.Id, "A viewer's", token)).Should().Be(ChangeResult.Gone);

        (await strangerPlots.DeleteAsync(plot.Id, token)).Should().Be(ChangeResult.Gone);
        (await strangerPlots.CreateAsync(pool.Id, "A stranger's", token)).Should().Be(ChangeResult.Gone);
        (await strangerPlots.GetAsync(plot.Id, token)).Should().BeNull();

        var forViewer = (await viewerPlots.GetAsync(plot.Id, token))!;
        forViewer.Name.Should().Be("The rent");
        forViewer.OpeningBalance.Should().Be(0m);
        forViewer.CanEdit.Should().BeFalse();
        (await editorPlots.GetAsync(plot.Id, token))!.CanEdit.Should().BeTrue();

        await using (var context = database.CreateContext())
        {
            (await context.Plots.Where(stored => stored.PoolId == pool.Id).Select(stored => stored.Name).ToListAsync(token)).Should().BeEquivalentTo("The rent", "Food");
        }
    }

    [Fact]
    public async Task WhatUsesAPlot_IsItsCommitments_ItsAllotmentsAndItsRecords_AsFarAsTheUserSeesThem()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var bills = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var food = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var idle = new Plot { Name = "Holiday", StartsOn = _january, CreatedAt = _now };
        var internet = Commitment("Internet", bills);
        var both = Commitment("From both", bills, food);
        var account = new BankAccount { Name = "Current", Currency = "GBP", StatedOn = new DateOnly(2026, 12, 31), CreatedAt = _now };
        var pool = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.AddRange([bills, food, idle]);
        pool.Lines.AddRange([internet, both]);
        pool.Rules.Add(new AllotmentRule { Plot = bills, Kind = AllotmentRuleKind.Needs, FromMonth = _january });
        pool.Rules.Add(new AllotmentRule { Plot = food, Kind = AllotmentRuleKind.Fixed, Amount = 200m, Currency = "GBP", FromMonth = _january });
        pool.Rules.Add(new AllotmentRule { Plot = food, Kind = AllotmentRuleKind.Fixed, Amount = 20m, Currency = "GBP", FromMonth = _january.AddMonths(6) });
        pool.BankAccounts.Add(account);

        var paid = new Record { BankAccount = account, Date = new DateOnly(2027, 1, 22), Description = "A MADE-UP NETWORK", Amount = -32m, Explanation = RecordExplanation.Line, Line = internet, CreatedAt = _now };
        var grocer = new Record { BankAccount = account, Date = new DateOnly(2027, 1, 12), Description = "CORNER GROCER", Amount = -41.20m, Explanation = RecordExplanation.Plots, CreatedAt = _now };
        grocer.Shares.Add(new RecordShare { Plot = food });
        var cafe = new Record { BankAccount = account, Date = new DateOnly(2027, 1, 14), Description = "RIVER CAFE", Amount = -6.50m, Explanation = RecordExplanation.Plots, CreatedAt = _now };
        cafe.Shares.Add(new RecordShare { Plot = food });
        var open = new Record { BankAccount = account, Date = new DateOnly(2027, 1, 16), Description = "HILL BOOKSHOP", Amount = -12.99m, Explanation = RecordExplanation.None, CreatedAt = _now };

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            context.AddRange(paid, grocer, cafe, open);
            await context.SaveChangesAsync(token);
        }

        var uses = await services.GetRequiredService<PlotService>().GetUsesAsync(pool.Id, token);

        uses.Should().HaveCount(3);
        uses[bills.Id].Should().Be(new PlotUse(2, 1, 1), "a record that pays a commitment is one of the plot it goes out of");
        uses[food.Id].Should().Be(new PlotUse(1, 2, 2));
        uses[idle.Id].Should().Be(new PlotUse(0, 0, 0));
        uses[idle.Id].IsNone.Should().BeTrue();
        uses[food.Id].IsNone.Should().BeFalse();

        (await strangerServices.GetRequiredService<PlotService>().GetUsesAsync(pool.Id, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task DeletingAPlot_TakesItsRulesAndShares_AndACommitmentLeftWithNoShare()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;

        var doomed = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var kept = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var pool = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.AddRange([doomed, kept]);
        pool.Lines.Add(Commitment("Wholly from the doomed plot", doomed));
        pool.Lines.Add(Commitment("From both", doomed, kept));
        pool.Rules.Add(new AllotmentRule { Plot = doomed, Kind = AllotmentRuleKind.Fixed, Amount = 30m, Currency = "GBP", FromMonth = _january });
        pool.Rules.Add(new AllotmentRule { Plot = kept, Kind = AllotmentRuleKind.Needs, FromMonth = _january });

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        await services.GetRequiredService<PlotService>().DeleteAsync(doomed.Id, token);

        await using (var context = database.CreateContext())
        {
            var left = await context.Pools.Include(stored => stored.Plots).Include(stored => stored.Lines).ThenInclude(line => line.Shares).Include(stored => stored.Rules).AsSplitQuery().SingleAsync(stored => stored.Id == pool.Id, token);

            left.Plots.Should().ContainSingle().Which.Id.Should().Be(kept.Id);
            left.Lines.Should().ContainSingle().Which.Name.Should().Be("From both");
            left.Lines[0].Shares.Should().ContainSingle().Which.PlotId.Should().Be(kept.Id);
            left.Rules.Should().ContainSingle().Which.Kind.Should().Be(AllotmentRuleKind.Needs);
        }
    }

    private static PlannedLine Commitment(string name, params Plot[] plots)
    {
        var line = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = name, Amount = 90m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 12), IntervalMonths = 1, CreatedAt = _now };
        line.Shares.AddRange(plots.Select(plot => new PlannedLineShare { Plot = plot }));

        return line;
    }
}