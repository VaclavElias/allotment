using Allotment.Infrastructure;

namespace Allotment.Tests.Services;

/// <summary>
/// What becomes of accounts, records and record rules when a plot, a planned line, a pool or a user goes.
/// A user's pool has two plots, a commitment with its one share in the first, an account with an import and
/// records explained in every way, and rules. A friend's pool has records and rules that reach into the
/// user's plot and line, and an import the user made.
/// </summary>
public class RecordDeletionTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 23, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);
    private static readonly DateOnly _day = new(2027, 1, 12);

    [Fact]
    public async Task DeletingAPlot_TakesItsSharesOfRecordsAndTheRulesThatLeadToIt_AndLeavesARecordWithNoShareUnexplained()
    {
        var token = TestContext.Current.CancellationToken;
        var world = await CreateWorldAsync(token);
        await using var services = world.Services;

        await services.GetRequiredService<PlotService>().DeleteAsync(world.BillsId, token);

        await using var context = database.CreateContext();
        var records = await RecordsAsync(context, world, token);

        (await context.Plots.AnyAsync(plot => plot.Id == world.BillsId, token)).Should().BeFalse();
        (await context.PlannedLines.AnyAsync(line => line.Id == world.EnergyId, token)).Should().BeFalse("the commitment had its one share in the plot");

        records["ENERGY CO"].Should().BeEquivalentTo(new { Explanation = RecordExplanation.None, PlannedLineId = (int?)null });
        records["HALF THE ENERGY"].Should().BeEquivalentTo(new { Explanation = RecordExplanation.None, PlannedLineId = (int?)null });
        records["CORNER GROCER"].Explanation.Should().Be(RecordExplanation.Plots);
        records["CORNER GROCER"].Shares.Should().ContainSingle().Which.PlotId.Should().Be(world.FoodId);
        records["A BILL OF THE HOME"].Explanation.Should().Be(RecordExplanation.None);
        records["A BILL OF THE HOME"].Shares.Should().BeEmpty();
        records["BOTH"].Explanation.Should().Be(RecordExplanation.Plots);
        records["BOTH"].Shares.Should().ContainSingle().Which.PlotId.Should().Be(world.FriendsPlotId);
        records["THE FRIEND'S OWN"].Shares.Should().ContainSingle();
        records["SAVINGS"].Explanation.Should().Be(RecordExplanation.Transfer);
        records["SALARY"].Explanation.Should().Be(RecordExplanation.Income);
        records.Should().HaveCount(9);

        (await RulesAsync(context, world, token)).Should().BeEquivalentTo(["GROCER", "SAVINGS", "OWN"]);
    }

    [Fact]
    public async Task DeletingAPlannedLine_LeavesTheRecordsThatPaidItUnexplained_AndTakesTheRulesThatLeadToIt()
    {
        var token = TestContext.Current.CancellationToken;
        var world = await CreateWorldAsync(token);
        await using var services = world.Services;

        await services.GetRequiredService<PlannedLineService>().DeleteAsync(world.EnergyId, token);

        await using var context = database.CreateContext();
        var records = await RecordsAsync(context, world, token);

        (await context.PlannedLines.AnyAsync(line => line.Id == world.EnergyId, token)).Should().BeFalse();

        records["ENERGY CO"].Should().BeEquivalentTo(new { Explanation = RecordExplanation.None, PlannedLineId = (int?)null });
        records["HALF THE ENERGY"].Should().BeEquivalentTo(new { Explanation = RecordExplanation.None, PlannedLineId = (int?)null });
        records["CORNER GROCER"].Shares.Should().HaveCount(2);
        records["A BILL OF THE HOME"].Explanation.Should().Be(RecordExplanation.Plots);
        records.Should().HaveCount(9);

        (await RulesAsync(context, world, token)).Should().BeEquivalentTo(["GROCER", "SAVINGS", "BILL", "OWN"]);
    }

    [Fact]
    public async Task DeletingAPool_TakesItsAccountsImportsRecordsAndRules_AndLeavesOtherPoolsRecordsUnexplained()
    {
        var token = TestContext.Current.CancellationToken;
        var world = await CreateWorldAsync(token);
        await using var services = world.Services;

        await services.GetRequiredService<PoolService>().DeleteAsync(world.HomeId, token);

        await using var context = database.CreateContext();

        await TheHomeIsGoneAndTheFriendsRecordsAreLeftAsync(context, world, token);

        (await context.StatementImports.SingleAsync(import => import.Id == world.UsersImportId, token)).UserId.Should().Be(world.UserId);
    }

    [Fact]
    public async Task DeletingTheAccount_TakesTheUsersRecords_AndLeavesAnImportIntoAnotherPoolWithNobodysName()
    {
        var token = TestContext.Current.CancellationToken;
        var world = await CreateWorldAsync(token);
        await using var services = world.Services;

        (await services.GetRequiredService<AccountService>().DeleteAccountAsync(token)).Should().BeTrue();

        await using var context = database.CreateContext();

        await TheHomeIsGoneAndTheFriendsRecordsAreLeftAsync(context, world, token);

        (await context.StatementImports.SingleAsync(import => import.Id == world.UsersImportId, token)).UserId.Should().BeNull();
    }

    [Fact]
    public async Task DeletingAllData_TakesTheUsersRecords_AndKeepsTheUser()
    {
        var token = TestContext.Current.CancellationToken;
        var world = await CreateWorldAsync(token);
        await using var services = world.Services;

        await services.GetRequiredService<AccountService>().DeleteDataAsync(token);

        await using var context = database.CreateContext();

        await TheHomeIsGoneAndTheFriendsRecordsAreLeftAsync(context, world, token);

        (await context.Users.AnyAsync(user => user.Id == world.UserId, token)).Should().BeTrue();
    }

    [Fact]
    public async Task MoneyInThatLosesWhatWasSaidOfIt_IsThePoolsIncomeAgain_AndIsOpenInTheOneWay()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;

        var bills = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var food = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var wages = new PlannedLine { Kind = PlannedLineKind.Income, Name = "Wages", Amount = 2000m, Currency = "GBP", StartsOn = _day, IntervalMonths = 1, CreatedAt = _now };
        var account = new BankAccount { Name = "Current", Currency = "GBP", CreatedAt = _now };
        account.Records.AddRange([
            Read(null, "WAGES", 2000m, RecordExplanation.Line, wages),
            Read(null, "A REFUND", 15m, RecordExplanation.Plots, null, bills),
            Read(null, "A BILL", -20m, RecordExplanation.Plots, null, bills),
            Read(null, "A REFUND FOR TWO", 8m, RecordExplanation.Plots, null, bills, food),
            Read(null, "INTEREST", 1m, RecordExplanation.Income),
            Read(null, "A SHOP", -5m, RecordExplanation.None),
            Read(null, "MOVED", 100m, RecordExplanation.Transfer)]);
        var home = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        home.Plots.AddRange([bills, food]);
        home.Lines.Add(wages);
        home.BankAccounts.Add(account);

        await using (var seeding = database.CreateContext())
        {
            seeding.Add(home);
            await seeding.SaveChangesAsync(token);
        }

        await services.GetRequiredService<PlannedLineService>().DeleteAsync(wages.Id, token);
        await services.GetRequiredService<PlotService>().DeleteAsync(bills.Id, token);

        await using var context = database.CreateContext();
        var records = await context.Records.AsNoTracking().Where(record => record.BankAccountId == account.Id).Include(record => record.Shares).ToDictionaryAsync(record => record.Description, token);

        records["WAGES"].Should().BeEquivalentTo(new { Explanation = RecordExplanation.Income, PlannedLineId = (int?)null }, "money in whose line is deleted is the pool's income, as it started (D67)");
        records["A REFUND"].Explanation.Should().Be(RecordExplanation.Income, "a refund whose last plot goes is the pool's income");
        records["A BILL"].Explanation.Should().Be(RecordExplanation.None);
        records["A REFUND FOR TWO"].Explanation.Should().Be(RecordExplanation.Plots, "it has a plot left");
        records["A REFUND FOR TWO"].Shares.Should().ContainSingle().Which.PlotId.Should().Be(food.Id);

        // The one definition, in code and in the database: what the code calls open is what a query finds open.
        var openInTheDatabase = await context.Records.Where(record => record.BankAccountId == account.Id).Open().Select(record => record.Description).ToListAsync(token);
        var openInCode = records.Values.Where(record => RecordExplaining.IsOpen(record.Explanation, record.Amount)).Select(record => record.Description);

        openInTheDatabase.Should().BeEquivalentTo(openInCode);
        openInTheDatabase.Should().BeEquivalentTo(["WAGES", "A REFUND", "A BILL", "INTEREST", "A SHOP"]);
        records.Values.Where(record => record.Shares.Count == 0 && record.Explanation != RecordExplanation.Transfer).Should().OnlyContain(record => record.Explanation == RecordExplaining.StartsAs(record.Amount), "what took an explanation away put the record back where it starts");
    }

    private static async Task TheHomeIsGoneAndTheFriendsRecordsAreLeftAsync(AllotmentDbContext context, World world, CancellationToken token)
    {
        (await context.Pools.AnyAsync(pool => pool.Id == world.HomeId, token)).Should().BeFalse();
        (await context.BankAccounts.AnyAsync(account => account.Id == world.CurrentId, token)).Should().BeFalse();
        (await context.StatementImports.AnyAsync(import => import.BankAccountId == world.CurrentId, token)).Should().BeFalse();
        (await context.Records.AnyAsync(record => record.BankAccountId == world.CurrentId, token)).Should().BeFalse();
        (await context.RecordRules.AnyAsync(rule => rule.PoolId == world.HomeId, token)).Should().BeFalse();

        var records = await RecordsAsync(context, world, token);

        records.Should().HaveCount(4);
        records["HALF THE ENERGY"].Should().BeEquivalentTo(new { Explanation = RecordExplanation.None, PlannedLineId = (int?)null, ImportId = (int?)world.UsersImportId });
        records["A BILL OF THE HOME"].Explanation.Should().Be(RecordExplanation.None);
        records["BOTH"].Shares.Should().ContainSingle().Which.PlotId.Should().Be(world.FriendsPlotId);
        records["THE FRIEND'S OWN"].Explanation.Should().Be(RecordExplanation.Plots);

        (await RulesAsync(context, world, token)).Should().BeEquivalentTo(["OWN"]);
    }

    // The records of the two accounts by their descriptions, each with its shares.
    private static async Task<Dictionary<string, Record>> RecordsAsync(AllotmentDbContext context, World world, CancellationToken token) =>
        await context.Records
            .Include(record => record.Shares)
            .Where(record => record.BankAccountId == world.CurrentId || record.BankAccountId == world.FriendsAccountId)
            .ToDictionaryAsync(record => record.Description, token);

    // What the rules of the two pools look for.
    private static async Task<List<string>> RulesAsync(AllotmentDbContext context, World world, CancellationToken token) =>
        await context.RecordRules
            .Where(rule => rule.PoolId == world.HomeId || rule.PoolId == world.FriendsPoolId)
            .Select(rule => rule.Contains)
            .ToListAsync(token);

    private async Task<World> CreateWorldAsync(CancellationToken token)
    {
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await friendServices.DisposeAsync();

        var bills = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var food = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var home = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        home.Plots.AddRange([bills, food]);

        var energy = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Energy", Amount = 90m, Currency = "GBP", StartsOn = _day, IntervalMonths = 1, CreatedAt = _now };
        energy.Shares.Add(new PlannedLineShare { Plot = bills });
        home.Lines.Add(energy);

        var current = new BankAccount { Name = "Current", Currency = "GBP", NumberEnd = "5678", StatedBalance = 100m, CreatedAt = _now };
        var import = new StatementImport { UserId = user.Id, Reader = "Lloyds Bank", RowsRead = 4, RowsNew = 4, FirstDate = _day, LastDate = _day, ImportedAt = _now };
        current.Imports.Add(import);
        current.Records.AddRange([
            Read(import, "ENERGY CO", -90m, RecordExplanation.Line, energy),
            Read(import, "CORNER GROCER", -40m, RecordExplanation.Plots, null, bills, food),
            Read(import, "SAVINGS", -200m, RecordExplanation.Transfer),
            Read(import, "SALARY", 2000m, RecordExplanation.Income),
            Read(null, "Typed by hand", -5m, RecordExplanation.None)]);
        home.BankAccounts.Add(current);

        home.RecordRules.Add(new RecordRule { Contains = "ENERGY", Direction = RecordDirection.Out, Explanation = RecordExplanation.Line, Line = energy });
        home.RecordRules.Add(new RecordRule { Contains = "GROCER", Explanation = RecordExplanation.Plots, Plot = food, Position = 1 });
        home.RecordRules.Add(new RecordRule { Contains = "SAVINGS", Explanation = RecordExplanation.Transfer, Position = 2 });

        var friendsPlot = new Plot { Name = "Personal", StartsOn = _january, CreatedAt = _now };
        var friendsPool = new Pool { OwnerId = friend.Id, Name = "The friend's", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        friendsPool.Plots.Add(friendsPlot);

        var friendsAccount = new BankAccount { Name = "The friend's current", Currency = "GBP", CreatedAt = _now };
        var usersImport = new StatementImport { UserId = user.Id, Reader = "Lloyds Bank", RowsRead = 1, RowsNew = 1, FirstDate = _day, LastDate = _day, ImportedAt = _now };
        friendsAccount.Imports.Add(usersImport);
        friendsAccount.Records.AddRange([
            Read(usersImport, "HALF THE ENERGY", -45m, RecordExplanation.Line, energy),
            Read(null, "A BILL OF THE HOME", -20m, RecordExplanation.Plots, null, bills),
            Read(null, "BOTH", -30m, RecordExplanation.Plots, null, bills, friendsPlot),
            Read(null, "THE FRIEND'S OWN", -10m, RecordExplanation.Plots, null, friendsPlot)]);
        friendsPool.BankAccounts.Add(friendsAccount);

        friendsPool.RecordRules.Add(new RecordRule { Contains = "HALF", Explanation = RecordExplanation.Line, Line = energy });
        friendsPool.RecordRules.Add(new RecordRule { Contains = "BILL", Explanation = RecordExplanation.Plots, Plot = bills, Position = 1 });
        friendsPool.RecordRules.Add(new RecordRule { Contains = "OWN", Explanation = RecordExplanation.Plots, Plot = friendsPlot, Position = 2 });

        await using var context = database.CreateContext();

        context.AddRange(home, friendsPool);
        await context.SaveChangesAsync(token);

        return new World(services, user.Id, home.Id, bills.Id, food.Id, energy.Id, current.Id, friendsPool.Id, friendsPlot.Id, friendsAccount.Id, usersImport.Id);
    }

    // A record as an import leaves it, with its row's key, or as it is typed by hand, with no import.
    private static Record Read(StatementImport? import, string description, decimal amount, RecordExplanation explanation, PlannedLine? line = null, params Plot[] plots)
    {
        var record = new Record
        {
            Import = import,
            Date = _day,
            Description = description,
            Amount = amount,
            RowKey = import is null ? null : new StatementRow(_day, null, description, amount, null).Key,
            Explanation = explanation,
            Line = line,
            CreatedAt = _now
        };

        record.Shares.AddRange(plots.Select(plot => new RecordShare { Plot = plot }));

        return record;
    }

    private sealed record World(
        ServiceProvider Services, int UserId, int HomeId, int BillsId, int FoodId, int EnergyId, int CurrentId,
        int FriendsPoolId, int FriendsPlotId, int FriendsAccountId, int UsersImportId);
}