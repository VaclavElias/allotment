namespace Allotment.Tests.Services;

public class PoolServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public async Task ACreatedPool_HasItsNameTrimmed_StartsThisMonth_AndIsListedInTheOrderOfCreation()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var poolService = services.GetRequiredService<PoolService>();
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Pools) ? 1 : 0;

        var home = await database.MadePoolAsync(poolService.CreateAsync("  Home  ", "GBP", token), token);
        var personal = await poolService.CreateAsync("Personal", "EUR", token);

        var listed = await poolService.GetPoolsAsync(token);
        listed.Select(pool => pool.Id).Should().Equal(home.Id, personal.Id);
        listed.Should().OnlyContain(pool => pool.Role == PoolRole.Owner);
        changes.Should().Be(2);

        await using var context = database.CreateContext();

        var stored = await context.Pools.SingleAsync(pool => pool.Id == home.Id, token);
        stored.Name.Should().Be("Home");
        stored.OwnerId.Should().Be(user.Id);
        stored.Currency.Should().Be("GBP");
        stored.OpeningRemainder.Should().Be(0m);
        stored.StartsOn.Should().Be(Month.Of(DateOnly.FromDateTime(DateTime.UtcNow)));
    }

    [Theory]
    [InlineData("", "GBP")]
    [InlineData("   ", "GBP")]
    [InlineData("Home", "XXX")]
    [InlineData("Home", "gbp")]
    public async Task AnEmptyNameOrAnUnknownCurrency_IsRefused(string name, string currency)
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);

        var poolService = services.GetRequiredService<PoolService>();

        var result = await poolService.CreateAsync(name, currency, token);

        result.Outcome.Should().Be(ChangeOutcome.Refused);
        result.Refusal.Should().NotBeNullOrWhiteSpace("a refusal says what is wrong");
        (await poolService.GetPoolsAsync(token)).Should().BeEmpty();
    }

    [Fact]
    public async Task TheOwner_RenamesColoursAndSetsTheOpening_RoundedToTheCurrency()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var poolService = services.GetRequiredService<PoolService>();
        var pool = await poolService.CreateAsync("Home", "JPY", token);

        await poolService.RenameAsync(pool.Id, " The home ", token);
        await poolService.SetColourAsync(pool.Id, Colour.Heather, token);
        await poolService.SetOpeningAsync(pool.Id, _january, 1200.6m, token);

        var stored = (await poolService.GetAsync(pool.Id, token))!;
        stored.Name.Should().Be("The home");
        stored.Colour.Should().Be(Colour.Heather);
        stored.StartsOn.Should().Be(_january);
        stored.OpeningRemainder.Should().Be(1201m, "a yen has no decimals");
        stored.CanEdit.Should().BeTrue();
    }

    [Fact]
    public async Task AMember_SeesThePoolWithTheirRole_AndAnEditorSetsTheOpeningButNotTheName()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (editorServices, editor) = await database.CreateServicesForNewUserAsync(token);
        await using var editorDisposal = editorServices;
        var (viewerServices, viewer) = await database.CreateServicesForNewUserAsync(token);
        await using var viewerDisposal = viewerServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var pool = new Pool { OwnerId = owner.Id, Name = "Shared", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Members.Add(new PoolMember { UserId = editor.Id, Role = PoolRole.Editor, AddedAt = _now });
        pool.Members.Add(new PoolMember { UserId = viewer.Id, Role = PoolRole.Viewer, AddedAt = _now });

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        var editorPools = editorServices.GetRequiredService<PoolService>();
        await editorPools.RenameAsync(pool.Id, "Taken over", token);
        await editorPools.SetColourAsync(pool.Id, Colour.Sky, token);
        await editorPools.DeleteAsync(pool.Id, token);
        await editorPools.SetOpeningAsync(pool.Id, _january, 250m, token);

        var viewerPools = viewerServices.GetRequiredService<PoolService>();
        await viewerPools.SetOpeningAsync(pool.Id, _january.AddMonths(3), 999m, token);

        var forEditor = (await editorPools.GetAsync(pool.Id, token))!;
        forEditor.Name.Should().Be("Shared");
        forEditor.Colour.Should().BeNull();
        forEditor.OpeningRemainder.Should().Be(250m);
        forEditor.StartsOn.Should().Be(_january);
        forEditor.Role.Should().Be(PoolRole.Editor);

        (await viewerPools.GetPoolsAsync(token)).Should().ContainSingle().Which.Role.Should().Be(PoolRole.Viewer);
        (await viewerPools.GetAsync(pool.Id, token))!.CanEdit.Should().BeFalse();

        var strangerPools = strangerServices.GetRequiredService<PoolService>();
        (await strangerPools.GetAsync(pool.Id, token)).Should().BeNull();
        (await strangerPools.GetPoolsAsync(token)).Should().BeEmpty();
    }

    [Fact]
    public async Task APool_ComesWithItsPlotsInTheirOrder()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var plotService = services.GetRequiredService<PlotService>();
        await plotService.CreateAsync(pool.Id, "Rent", token);
        await plotService.CreateAsync(pool.Id, "Food", token);

        var loaded = await services.GetRequiredService<PoolService>().GetAsync(pool.Id, token);

        loaded!.Plots.Select(plot => plot.Name).Should().Equal("Rent", "Food");
    }

    [Fact]
    public async Task DeletingAPool_TakesAllOfIt_AndWhatOtherPoolsHaveInItsPlots()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;

        var doomedPlot = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var doomed = new Pool { OwnerId = user.Id, Name = "Doomed", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        doomed.Plots.Add(doomedPlot);

        var keptPlot = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var kept = new Pool { OwnerId = user.Id, Name = "Kept", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        kept.Plots.Add(keptPlot);

        doomed.Lines.Add(Commitment("The doomed pool's own", doomedPlot));
        doomed.Rules.Add(new AllotmentRule { Plot = keptPlot, Kind = AllotmentRuleKind.Fixed, Amount = 20m, Currency = "GBP", FromMonth = _january });
        kept.Lines.Add(Commitment("Wholly from the doomed plot", doomedPlot));
        kept.Lines.Add(Commitment("From both", doomedPlot, keptPlot));
        kept.Rules.Add(new AllotmentRule { Plot = doomedPlot, Kind = AllotmentRuleKind.Fixed, Amount = 30m, Currency = "GBP", FromMonth = _january });
        kept.Rules.Add(new AllotmentRule { Plot = keptPlot, Kind = AllotmentRuleKind.Needs, FromMonth = _january });

        await using (var context = database.CreateContext())
        {
            context.AddRange(doomed, kept);
            await context.SaveChangesAsync(token);
        }

        await services.GetRequiredService<PoolService>().DeleteAsync(doomed.Id, token);

        await using (var context = database.CreateContext())
        {
            (await context.Pools.AnyAsync(pool => pool.Id == doomed.Id, token)).Should().BeFalse();
            (await context.Plots.AnyAsync(plot => plot.Id == doomedPlot.Id, token)).Should().BeFalse();

            var left = await context.Pools.Include(pool => pool.Plots).Include(pool => pool.Lines).ThenInclude(line => line.Shares).Include(pool => pool.Rules).AsSplitQuery().SingleAsync(pool => pool.Id == kept.Id, token);

            left.Plots.Should().ContainSingle();
            left.Lines.Should().ContainSingle("a commitment that has no share left goes with its last one").Which.Name.Should().Be("From both");
            left.Lines[0].Shares.Should().ContainSingle().Which.PlotId.Should().Be(keptPlot.Id);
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