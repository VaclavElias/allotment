namespace Allotment.Tests.Services;

/// <summary>
/// The planned line's save, the first that names a version (Q36): the version stands for the line with its
/// parts, a save that is late stores nothing, and one that asks for what is stored writes nothing.
/// </summary>
public class PlannedLineVersionTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateOnly _firstDay = new(2027, 1, 12);

    [Fact]
    public async Task ASaveOfThePartsAlone_MovesTheVersion_AndALateSaveStoresNothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var made = await MakeAsync(services, token);
        var lines = services.GetRequiredService<PlannedLineService>();
        var notices = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += _ => notices++;

        // Only the weights change: the line's own row holds what it held, and is written all the same.
        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { Shares = [new(made.Bills.Id, 1), new(made.Office.Id, 1)] }, made.Line.Version, token)).Should().Be(ChangeResult.Stored);

        var moved = await LineAsync(lines, made, token);
        moved.Version.Should().NotEqual(made.Line.Version);
        moved.Parts.Select(part => part.Parts).Should().Equal(1m, 1m);
        notices.Should().Be(1);

        // A dialog that was opened before holds the first version, and what was typed in it is not stored.
        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { Name = "Typed over the old one" }, made.Line.Version, token)).Should().Be(ChangeResult.ChangedMeanwhile);

        var after = await LineAsync(lines, made, token);
        after.Name.Should().Be("Energy");
        after.Parts.Select(part => part.Parts).Should().Equal(1m, 1m);
        after.Version.Should().Equal(moved.Version);
        notices.Should().Be(1, "a save that stored nothing tells nobody");

        // Opened again, it is saved by the version it has now.
        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { Name = "Gas", Shares = [new(made.Bills.Id, 1)] }, moved.Version, token)).Should().Be(ChangeResult.Stored);
        (await LineAsync(lines, made, token)).Should().Match<LineSummary>(line => line.Name == "Gas" && line.Parts.Count == 1 && line.Parts[0].PlotId == made.Bills.Id);
    }

    [Fact]
    public async Task ASaveThatAsksForWhatIsStored_WritesNothing_AndLeavesTheVersion()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var made = await MakeAsync(services, token);
        var writes = new BeforeCommand(IsAWrite, () => Task.CompletedTask);
        await using var watched = database.CreateServicesFor(user, writes);
        var lines = watched.GetRequiredService<PlannedLineService>();
        var notices = 0;
        watched.GetRequiredService<ChangeNotifier>().Changed += _ => notices++;

        // The name is trimmed and the amount rounded before they are compared.
        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { Name = "  Energy ", Amount = 100.004m }, made.Line.Version, token)).Should().Be(ChangeResult.Unchanged);

        writes.Matches.Should().Be(0);
        notices.Should().Be(0);
        (await LineAsync(lines, made, token)).Version.Should().Equal(made.Line.Version);

        // What somebody stored meanwhile is what a late save asks for: there is nothing to store, and nothing to refuse.
        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { Amount = 120m }, made.Line.Version, token)).Should().Be(ChangeResult.Stored);
        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { Amount = 120m }, made.Line.Version, token)).Should().Be(ChangeResult.Unchanged);
    }

    [Fact]
    public async Task OfTwoSavesThatMeet_TheOneThatWritesSecondStoresNothing_NeitherOfTheLineNorOfItsParts()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var made = await MakeAsync(services, token);
        await using var otherWindow = database.CreateServicesFor(user);

        // The other window's save is stored after this one has read the line and before it writes it.
        var meanwhile = new BeforeCommand(BeforeCommand.Updates("PlannedLines"), () => otherWindow.GetRequiredService<PlannedLineService>().UpdateAsync(made.Line.Id, AsStored(made) with { Amount = 120m }, made.Line.Version, token));
        await using var thisWindow = database.CreateServicesFor(user, meanwhile);
        var notices = 0;
        thisWindow.GetRequiredService<ChangeNotifier>().Changed += _ => notices++;

        var late = await thisWindow.GetRequiredService<PlannedLineService>().UpdateAsync(made.Line.Id, AsStored(made) with { Name = "Late", Shares = [new(made.Bills.Id, 1)] }, made.Line.Version, token);

        late.Should().Be(ChangeResult.ChangedMeanwhile);
        meanwhile.Matches.Should().Be(1);
        notices.Should().Be(0);

        var stored = await LineAsync(services.GetRequiredService<PlannedLineService>(), made, token);
        stored.Name.Should().Be("Energy");
        stored.Amount.Amount.Should().Be(120m);
        stored.Parts.Select(part => (part.PlotId, part.Parts)).Should().Equal((made.Bills.Id, 2m), (made.Office.Id, 1m));
    }

    [Fact]
    public async Task ASaveThatMeetsTheDeletionOfAPlotItDividesInto_StoresNothing()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var made = await MakeAsync(services, token);
        await using var otherWindow = database.CreateServicesFor(user);

        // The plot goes, with its part of the line, after this save has read the line and before it writes it.
        var meanwhile = new BeforeCommand(BeforeCommand.Updates("PlannedLines"), () => otherWindow.GetRequiredService<PlotService>().DeleteAsync(made.Office.Id, token));
        await using var thisWindow = database.CreateServicesFor(user, meanwhile);

        var late = await thisWindow.GetRequiredService<PlannedLineService>().UpdateAsync(made.Line.Id, AsStored(made) with { Amount = 130m, Shares = [new(made.Bills.Id, 1), new(made.Office.Id, 3)] }, made.Line.Version, token);

        late.Should().Be(ChangeResult.ChangedMeanwhile);
        meanwhile.Matches.Should().Be(1);

        var stored = await LineAsync(services.GetRequiredService<PlannedLineService>(), made, token);
        stored.Amount.Amount.Should().Be(100m);
        stored.Parts.Should().ContainSingle().Which.Should().Match<PlotPart>(part => part.PlotId == made.Bills.Id && part.Parts == 2m);
    }

    [Fact]
    public async Task APlotThatIsDeleted_MovesTheVersionOfALineThatLosesAPartAndStays_AndOfNoOther()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var made = await MakeAsync(services, token);
        var lines = services.GetRequiredService<PlannedLineService>();
        var water = await database.MadeLineAsync(lines.CreateAsync(made.Pool.Id, PlannedLineKind.Commitment, Input("Water", 30m, [new(made.Bills.Id)]), token), token);

        await services.GetRequiredService<PlotService>().DeleteAsync(made.Office.Id, token);

        var listed = await lines.GetPoolLinesAsync(made.Pool.Id, token);
        var energy = listed.Single(line => line.Id == made.Line.Id);
        energy.Parts.Should().ContainSingle().Which.PlotId.Should().Be(made.Bills.Id);
        energy.Version.Should().NotEqual(made.Line.Version);
        listed.Single(line => line.Id == water.Id).Version.Should().Equal(water.Version);

        // A dialog that was opened with both parts is late, whatever it sends.
        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { Amount = 90m }, made.Line.Version, token)).Should().Be(ChangeResult.ChangedMeanwhile);
        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { Amount = 90m, Shares = [new(made.Bills.Id, 2)] }, made.Line.Version, token)).Should().Be(ChangeResult.ChangedMeanwhile);
        (await LineAsync(lines, made, token)).Amount.Amount.Should().Be(100m);
    }

    [Fact]
    public async Task ASave_SaysWhatWasTypedWrong_AndWhatIsGone_AndStoresNothingOfEither()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var made = await MakeAsync(services, token);
        await using var strangers = await database.SignInNewUserAsync(token);
        var strangersPool = await strangers.GetRequiredService<PoolService>().CreateAsync("Somebody else's", "GBP", token);
        var strangersPlot = await strangers.GetRequiredService<PlotService>().CreateAsync(strangersPool.Id, "Theirs", token);
        var lines = services.GetRequiredService<PlannedLineService>();
        var version = made.Line.Version;

        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { EndsOn = _firstDay.AddDays(-1) }, version, token)).Should().Be(ChangeResult.Refused("A line's last date is not before its first."));
        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { Shares = [] }, version, token)).Should().Be(ChangeResult.Refused("A commitment goes out of at least one plot."));
        (await lines.UpdateAsync(made.Line.Id, AsStored(made) with { Shares = [new(strangersPlot.Id)] }, version, token)).Should().Be(ChangeResult.Gone);
        (await lines.UpdateAsync(made.Line.Id + 1000, AsStored(made) with { Amount = 90m }, version, token)).Should().Be(ChangeResult.Gone);
        (await strangers.GetRequiredService<PlannedLineService>().UpdateAsync(made.Line.Id, AsStored(made) with { Amount = 90m }, version, token)).Should().Be(ChangeResult.Gone);

        (await LineAsync(lines, made, token)).Should().Match<LineSummary>(line => line.Amount.Amount == 100m && line.Schedule.EndsOn == null && line.Parts.Count == 2 && line.Version.SequenceEqual(version));
    }

    // A pool with two plots and a commitment that goes out of both, two to one.
    private async Task<Made> MakeAsync(IServiceProvider services, CancellationToken token)
    {
        var pool = await database.MadePoolAsync(services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token), token);
        var plotService = services.GetRequiredService<PlotService>();
        var bills = await database.MadePlotAsync(plotService.CreateAsync(pool.Id, "Bills", token), token);
        var office = await database.MadePlotAsync(plotService.CreateAsync(pool.Id, "Office", token), token);
        var line = await database.MadeLineAsync(services.GetRequiredService<PlannedLineService>().CreateAsync(pool.Id, PlannedLineKind.Commitment, Input("Energy", 100m, [new(bills.Id, 2), new(office.Id, 1)]), token), token);

        return new Made(pool, bills, office, line);
    }

    private static PlannedLineInput Input(string name, decimal amount, IReadOnlyList<PlannedShareInput> shares) => new()
    {
        Name = name,
        Amount = amount,
        Currency = "GBP",
        StartsOn = _firstDay,
        IntervalMonths = 1,
        Shares = shares
    };

    private static bool IsAWrite(string commandText) =>
        commandText.Contains("UPDATE", StringComparison.Ordinal) || commandText.Contains("INSERT", StringComparison.Ordinal) || commandText.Contains("DELETE", StringComparison.Ordinal);

    // What a dialog that was opened over the line as it was made sends when nothing is typed.
    private static PlannedLineInput AsStored(Made made) => Input("Energy", 100m, [new(made.Bills.Id, 2), new(made.Office.Id, 1)]);

    private static async Task<LineSummary> LineAsync(PlannedLineService lines, Made made, CancellationToken token) =>
        (await lines.GetPoolLinesAsync(made.Pool.Id, token)).Single(line => line.Id == made.Line.Id);

    private sealed record Made(Pool Pool, Plot Bills, Plot Office, PlannedLine Line);
}