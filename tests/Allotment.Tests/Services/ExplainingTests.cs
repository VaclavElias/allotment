namespace Allotment.Tests.Services;

/// <summary>
/// What a record is: <see cref="RecordService.ExplainAsync"/>, the unexplained and the planned lines offered.
/// </summary>
public class ExplainingTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public async Task ARecord_PaysALine_IsGivenToPlotsByParts_IsATransfer_AndIsUnexplainedAgain()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var recordService = services.GetRequiredService<RecordService>();
        var bill = await NewRecordAsync(home.AccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -32m, token);
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += change => changes += change == DataChange.Records ? 1 : 0;

        await recordService.ExplainAsync([bill], ExplanationInput.Line(home.InternetId), token);

        var paid = (await recordService.GetPoolRecordsAsync(home.PoolId, _january, token)).Single();
        paid.Should().BeEquivalentTo(new { Explanation = RecordExplanation.Line, PlannedLineId = (int?)home.InternetId });
        paid.Line!.Name.Should().Be("Internet");
        paid.Shares.Should().BeEmpty("a record that pays a line goes where the line goes");

        await recordService.ExplainAsync([bill], ExplanationInput.Plots(new RecordShareInput(home.FoodId, 2), new RecordShareInput(home.BillsId)), token);

        var shared = (await recordService.GetPoolRecordsAsync(home.PoolId, _january, token)).Single();
        shared.Should().BeEquivalentTo(new { Explanation = RecordExplanation.Plots, PlannedLineId = (int?)null });
        shared.Shares.Select(share => (share.Plot!.Name, share.Parts, share.Amount)).Should().BeEquivalentTo([("Food", 2m, -21.33m), ("Bills", 1m, -10.67m)]);

        await recordService.ExplainAsync([bill], ExplanationInput.Plots(new RecordShareInput(home.BillsId, 3)), token);

        (await recordService.GetPoolRecordsAsync(home.PoolId, _january, token)).Single().Shares.Select(share => (share.PlotId, share.Parts, share.Amount)).Should().Equal((home.BillsId, 3m, -32m));

        await recordService.ExplainAsync([bill], ExplanationInput.Of(RecordExplanation.Transfer), token);

        var moved = (await recordService.GetPoolRecordsAsync(home.PoolId, _january, token)).Single();
        moved.Explanation.Should().Be(RecordExplanation.Transfer);
        moved.Shares.Should().BeEmpty();

        await recordService.ExplainAsync([bill], ExplanationInput.Of(RecordExplanation.None), token);

        (await recordService.GetPoolRecordsAsync(home.PoolId, _january, token)).Single().Explanation.Should().Be(RecordExplanation.None);
        changes.Should().Be(5);
    }

    [Fact]
    public async Task MoneyIn_IsALineOfIncome_ARefundToAPlot_OrIncomeAgainWhenNothingIsSaid()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var recordService = services.GetRequiredService<RecordService>();
        var pay = await NewRecordAsync(home.AccountId, new DateOnly(2027, 1, 25), "A MADE-UP EMPLOYER", 2400m, token);

        await recordService.ExplainAsync([pay], ExplanationInput.Line(home.SalaryId), token);
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Line, home.SalaryId));

        await recordService.ExplainAsync([pay], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token);
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Plots, null));

        await recordService.ExplainAsync([pay], ExplanationInput.Of(RecordExplanation.None), token);
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Income, null), "money in is income until something else is said");
    }

    [Fact]
    public async Task WhatDoesNotFitARecord_LeavesItAsItIs_AndWhatIsNoExplanationIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var elsewhere = await NewHouseholdAsync(user.Id, token);
        var recordService = services.GetRequiredService<RecordService>();
        var shop = await NewRecordAsync(home.AccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -4.34m, token);
        var pay = await NewRecordAsync(home.AccountId, new DateOnly(2027, 1, 25), "A MADE-UP EMPLOYER", 2400m, token);

        await recordService.ExplainAsync([shop], ExplanationInput.Of(RecordExplanation.Income), token);
        await recordService.ExplainAsync([shop], ExplanationInput.Line(home.SalaryId), token);
        await recordService.ExplainAsync([pay], ExplanationInput.Line(home.InternetId), token);
        await recordService.ExplainAsync([shop], ExplanationInput.Line(elsewhere.InternetId), token);
        await recordService.ExplainAsync([shop], ExplanationInput.Line(int.MaxValue), token);
        await recordService.ExplainAsync([shop], ExplanationInput.Plots(new RecordShareInput(home.FoodId), new RecordShareInput(int.MaxValue)), token);

        (await ExplanationAsync(shop, token)).Should().Be((RecordExplanation.None, null));
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Income, null));

        ExplanationInput[] refused =
        [
            new() { Explanation = RecordExplanation.Line },
            new() { Explanation = RecordExplanation.Plots },
            ExplanationInput.Plots(new RecordShareInput(home.FoodId), new RecordShareInput(home.FoodId)),
            ExplanationInput.Plots(new RecordShareInput(home.FoodId, 0)),
            new() { Explanation = RecordExplanation.Transfer, PlannedLineId = home.InternetId }
        ];

        foreach (var said in refused)
        {
            var explain = () => recordService.ExplainAsync([shop], said, token);

            await explain.Should().ThrowAsync<ArgumentException>();
        }
    }

    [Fact]
    public async Task SeveralRecords_AreExplainedAtOnce_AndTheUnexplainedAreCountedAndListed()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var recordService = services.GetRequiredService<RecordService>();
        var grocer = await NewRecordAsync(home.AccountId, new DateOnly(2026, 11, 12), "CORNER GROCER", -4.34m, token);
        var cafe = await NewRecordAsync(home.AccountId, new DateOnly(2027, 1, 12), "RIVER CAFE", -17m, token);
        var books = await NewRecordAsync(home.AccountId, new DateOnly(2027, 2, 3), "HILL BOOKSHOP", -12.99m, token);
        var pay = await NewRecordAsync(home.AccountId, new DateOnly(2027, 1, 25), "A MADE-UP EMPLOYER", 2400m, token);

        (await recordService.GetUnexplainedCountAsync(home.PoolId, token)).Should().Be(3, "money in is income and waits for nobody");
        (await recordService.GetPoolUnexplainedAsync(home.PoolId, token)).Select(record => record.Id).Should().Equal(books, cafe, grocer);

        // Income fits the money in alone, and plots fit all four.
        await recordService.ExplainAsync([grocer, cafe, pay], ExplanationInput.Of(RecordExplanation.Income), token);
        (await recordService.GetUnexplainedCountAsync(home.PoolId, token)).Should().Be(3);

        await recordService.ExplainAsync([grocer, cafe], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token);

        (await recordService.GetUnexplainedCountAsync(home.PoolId, token)).Should().Be(1);
        (await recordService.GetPoolUnexplainedAsync(home.PoolId, token)).Should().ContainSingle().Which.Description.Should().Be("HILL BOOKSHOP");
        (await ExplanationAsync(cafe, token)).Should().Be((RecordExplanation.Plots, null));
    }

    [Fact]
    public async Task ARecord_IsOfferedTheLineItLooksLike_AndTheOffersThatAreAcceptedExplainIt()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var elsewhere = await NewHouseholdAsync(user.Id, token);
        var recordService = services.GetRequiredService<RecordService>();
        var bill = await NewRecordAsync(home.AccountId, new DateOnly(2026, 11, 20), "A MADE-UP NETWORK", -32m, token);
        var dearerBill = await NewRecordAsync(home.AccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -33.5m, token);
        var shop = await NewRecordAsync(home.AccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -4.34m, token);
        var pay = await NewRecordAsync(home.AccountId, new DateOnly(2027, 1, 25), "A MADE-UP EMPLOYER", 2400m, token);

        var offers = await recordService.GetLineOffersAsync(home.PoolId, token);

        offers.Select(offer => (offer.Record.Id, offer.Line.Name, offer.IsSure)).Should().Equal((pay, "Salary", true), (dearerBill, "Internet", false), (bill, "Internet", true));
        (await ExplanationAsync(bill, token)).Should().Be((RecordExplanation.None, null), "an offer changes nothing");

        // The shop is given a line it was not offered, which is the user's to say; a line of another pool is not.
        await recordService.ExplainByLinesAsync(new Dictionary<int, int> { [bill] = home.InternetId, [pay] = home.SalaryId, [shop] = home.InternetId, [dearerBill] = elsewhere.InternetId }, token);

        (await ExplanationAsync(bill, token)).Should().Be((RecordExplanation.Line, home.InternetId));
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Line, home.SalaryId));
        (await ExplanationAsync(shop, token)).Should().Be((RecordExplanation.Line, home.InternetId));
        (await ExplanationAsync(dearerBill, token)).Should().Be((RecordExplanation.None, null));
        (await recordService.GetLineOffersAsync(home.PoolId, token)).Should().ContainSingle().Which.Record.Id.Should().Be(dearerBill);
    }

    [Fact]
    public async Task WhatRepeatsWithNoLine_IsOffered_UntilItsRecordsPayALine_AndOnlyToWhoSeesThePool()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (strangerServices, _) = await database.CreateServicesForNewUserAsync(token);
        await using var strangerDisposal = strangerServices;
        var home = await NewHouseholdAsync(user.Id, token);
        var recordService = services.GetRequiredService<RecordService>();
        var lastMonth = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3);
        var gym = new List<int>();

        // Three payments a month apart, the last one three days ago, a shop of no regular day, and a
        // payment that looks like the planned bill.
        foreach (var monthsBack in new[] { 2, 1, 0 })
        {
            gym.Add(await NewRecordAsync(home.AccountId, lastMonth.AddMonths(-monthsBack), $"A MADE-UP GYM REF {monthsBack + 10}", -40m, token));
            await NewRecordAsync(home.AccountId, lastMonth.AddMonths(-monthsBack), "A MADE-UP NETWORK", -32m, token);
        }

        await NewRecordAsync(home.AccountId, lastMonth.AddDays(-1), "CORNER GROCER", -4.34m, token);
        await recordService.ExplainAsync([gym[0]], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token);

        var repeat = (await recordService.GetRepeatsAsync(home.PoolId, token)).Should().ContainSingle("the bill has its line, and the shop came once").Which;

        repeat.Should().BeEquivalentTo(new { Kind = PlannedLineKind.Commitment, Words = "A MADE-UP GYM REF", Amount = 40m, Currency = "GBP", IntervalMonths = 1, PlotId = (int?)home.FoodId });
        repeat.Records.Select(record => record.Id).Should().Equal(gym);
        (await strangerServices.GetRequiredService<RecordService>().GetRepeatsAsync(home.PoolId, token)).Should().BeEmpty("the pool is not shared with them");

        await recordService.ExplainAsync(gym, ExplanationInput.Line(home.InternetId), token);

        (await recordService.GetRepeatsAsync(home.PoolId, token)).Should().BeEmpty("the records pay a line now");
    }

    [Fact]
    public async Task ARecord_IsExplainedByThePoolsEditors_AndOnlyIntoPlotsTheyMayChange()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (editorServices, editor) = await database.CreateServicesForNewUserAsync(token);
        await using var editorDisposal = editorServices;
        var (viewerServices, viewer) = await database.CreateServicesForNewUserAsync(token);
        await using var viewerDisposal = viewerServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var shared = await NewHouseholdAsync(owner.Id, token, (editor.Id, PoolRole.Editor), (viewer.Id, PoolRole.Viewer));
        var ownersOwn = await NewHouseholdAsync(owner.Id, token);
        var shop = await NewRecordAsync(shared.AccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -4.34m, token);
        var transfer = ExplanationInput.Of(RecordExplanation.Transfer);

        await viewerServices.GetRequiredService<RecordService>().ExplainAsync([shop], transfer, token);
        await strangerServices.GetRequiredService<RecordService>().ExplainAsync([shop], transfer, token);
        await viewerServices.GetRequiredService<RecordService>().ExplainByLinesAsync(new Dictionary<int, int> { [shop] = shared.InternetId }, token);
        await editorServices.GetRequiredService<RecordService>().ExplainAsync([shop], ExplanationInput.Plots(new RecordShareInput(ownersOwn.FoodId)), token);

        (await ExplanationAsync(shop, token)).Should().Be((RecordExplanation.None, null));
        (await strangerServices.GetRequiredService<RecordService>().GetUnexplainedCountAsync(shared.PoolId, token)).Should().Be(0);
        (await strangerServices.GetRequiredService<RecordService>().GetPoolUnexplainedAsync(shared.PoolId, token)).Should().BeEmpty();
        (await strangerServices.GetRequiredService<RecordService>().GetLineOffersAsync(shared.PoolId, token)).Should().BeEmpty();
        (await viewerServices.GetRequiredService<RecordService>().GetUnexplainedCountAsync(shared.PoolId, token)).Should().Be(1);

        await editorServices.GetRequiredService<RecordService>().ExplainAsync([shop], ExplanationInput.Plots(new RecordShareInput(shared.FoodId)), token);
        (await ExplanationAsync(shop, token)).Should().Be((RecordExplanation.Plots, null));

        // The owner gives it to a plot of a pool the viewer does not see: the viewer sees the record without that share.
        await ownerServices.GetRequiredService<RecordService>().ExplainAsync([shop], ExplanationInput.Plots(new RecordShareInput(shared.FoodId), new RecordShareInput(ownersOwn.FoodId)), token);

        var seen = (await viewerServices.GetRequiredService<RecordService>().GetPoolRecordsAsync(shared.PoolId, _january, token)).Single();
        seen.Shares.Select(share => (share.PlotId, share.Amount)).Should().Equal((shared.FoodId, -2.17m));
    }

    // A pool in pounds with two plots, a salary, a commitment for the internet out of Bills, and an account.
    private async Task<Household> NewHouseholdAsync(int ownerId, CancellationToken token, params (int UserId, PoolRole Role)[] members)
    {
        var food = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var bills = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var salary = new PlannedLine { Kind = PlannedLineKind.Income, Name = "Salary", Amount = 2400m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 25), IntervalMonths = 1, CreatedAt = _now };
        var internet = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Internet", Amount = 32m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 22), IntervalMonths = 1, CreatedAt = _now };
        internet.Shares.Add(new PlannedLineShare { Plot = bills });
        var account = new Account { Name = "Current", Currency = "GBP", StatedOn = new DateOnly(2026, 12, 31), CreatedAt = _now };
        var pool = new Pool { OwnerId = ownerId, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.AddRange([food, bills]);
        pool.Lines.AddRange([salary, internet]);
        pool.Accounts.Add(account);
        pool.Members.AddRange(members.Select(member => new PoolMember { UserId = member.UserId, Role = member.Role, AddedAt = _now }));

        await using var context = database.CreateContext();

        context.Add(pool);
        await context.SaveChangesAsync(token);

        return new Household(pool.Id, account.Id, food.Id, bills.Id, salary.Id, internet.Id);
    }

    // A record as a statement or a hand leaves it: money in as income, and money out not explained.
    private async Task<int> NewRecordAsync(int accountId, DateOnly date, string description, decimal amount, CancellationToken token)
    {
        var record = new Record { AccountId = accountId, Date = date, Description = description, Amount = amount, Explanation = amount > 0 ? RecordExplanation.Income : RecordExplanation.None, CreatedAt = _now };

        await using var context = database.CreateContext();

        context.Add(record);
        await context.SaveChangesAsync(token);

        return record.Id;
    }

    private async Task<(RecordExplanation Explanation, int? LineId)> ExplanationAsync(int recordId, CancellationToken token)
    {
        await using var context = database.CreateContext();

        var record = await context.Records.AsNoTracking().SingleAsync(record => record.Id == recordId, token);

        return (record.Explanation, record.PlannedLineId);
    }

    private sealed record Household(int PoolId, int AccountId, int FoodId, int BillsId, int SalaryId, int InternetId);
}