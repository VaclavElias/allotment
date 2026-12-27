namespace Allotment.Tests.Services;

/// <summary>
/// What a record is: <see cref="ExplainingService"/> by hand, by the lines that were offered and by a line
/// made of records, with how each ended, and the unexplained and the planned lines offered.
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
        var explaining = services.GetRequiredService<ExplainingService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var bill = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -32m, token);
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Records) ? 1 : 0;

        (await explaining.ExplainAsync([bill], ExplanationInput.Line(home.InternetId), token)).Should().Be(ChangeResult.Stored);

        var paid = (await recordQueries.GetPoolRecordsAsync(home.PoolId, new RecordFilter { Month = _january }, token)).Single();
        paid.Explanation.Should().Be(RecordExplanation.Line);
        paid.Line.Should().BeEquivalentTo(new { Id = home.InternetId, Name = "Internet", Kind = PlannedLineKind.Commitment, HasPlotElsewhere = false });
        paid.Line!.Plots.Select(plot => plot.Name).Should().Equal("Bills");
        paid.Shares.Should().BeEmpty("a record that pays a line goes where the line goes");

        await explaining.ExplainAsync([bill], ExplanationInput.Plots(new RecordShareInput(home.FoodId, 2), new RecordShareInput(home.BillsId)), token);

        var shared = (await recordQueries.GetPoolRecordsAsync(home.PoolId, new RecordFilter { Month = _january }, token)).Single();
        shared.Explanation.Should().Be(RecordExplanation.Plots);
        shared.Line.Should().BeNull();
        shared.HasPartElsewhere.Should().BeFalse();
        shared.Shares.Select(share => (share.Plot.Name, share.Parts, share.Amount)).Should().BeEquivalentTo([("Food", 2m, -21.33m), ("Bills", 1m, -10.67m)]);

        await explaining.ExplainAsync([bill], ExplanationInput.Plots(new RecordShareInput(home.BillsId, 3)), token);

        (await recordQueries.GetPoolRecordsAsync(home.PoolId, new RecordFilter { Month = _january }, token)).Single().Shares.Select(share => (share.PlotId, share.Parts, share.Amount)).Should().Equal((home.BillsId, 3m, -32m));

        await explaining.ExplainAsync([bill], ExplanationInput.Of(RecordExplanation.Transfer), token);

        var moved = (await recordQueries.GetPoolRecordsAsync(home.PoolId, new RecordFilter { Month = _january }, token)).Single();
        moved.Explanation.Should().Be(RecordExplanation.Transfer);
        moved.Shares.Should().BeEmpty();

        await explaining.ExplainAsync([bill], ExplanationInput.Of(RecordExplanation.None), token);

        (await recordQueries.GetPoolRecordsAsync(home.PoolId, new RecordFilter { Month = _january }, token)).Single().Explanation.Should().Be(RecordExplanation.None);
        changes.Should().Be(5);

        (await explaining.ExplainAsync([bill], ExplanationInput.Of(RecordExplanation.None), token)).Should().Be(ChangeResult.Unchanged, "a record that is as said already is not written");
        changes.Should().Be(5, "what changed nothing tells nobody");
    }

    [Fact]
    public async Task MoneyIn_IsALineOfIncome_ARefundToAPlot_OrIncomeAgainWhenNothingIsSaid()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var explaining = services.GetRequiredService<ExplainingService>();
        var pay = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 25), "A MADE-UP EMPLOYER", 2400m, token);

        await explaining.ExplainAsync([pay], ExplanationInput.Line(home.SalaryId), token);
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Line, home.SalaryId));

        await explaining.ExplainAsync([pay], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token);
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Plots, null));

        await explaining.ExplainAsync([pay], ExplanationInput.Of(RecordExplanation.None), token);
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Income, null), "money in is income until something else is said");
    }

    [Fact]
    public async Task WhatDoesNotFitARecord_IsRefusedWithASentence_AndWhatIsNoExplanationIsAMistakeOfTheCode()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var elsewhere = await NewHouseholdAsync(user.Id, token);
        var explaining = services.GetRequiredService<ExplainingService>();
        var shop = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -4.34m, token);
        var pay = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 25), "A MADE-UP EMPLOYER", 2400m, token);

        const string DoesNotFit = "*does not fit the record*";
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += _ => changes++;

        (await explaining.ExplainAsync([shop], ExplanationInput.Of(RecordExplanation.Income), token)).Refusal.Should().Match(DoesNotFit);
        (await explaining.ExplainAsync([shop], ExplanationInput.Line(home.SalaryId), token)).Refusal.Should().Match(DoesNotFit);
        (await explaining.ExplainAsync([pay], ExplanationInput.Line(home.InternetId), token)).Refusal.Should().Match(DoesNotFit);
        (await explaining.ExplainAsync([shop], ExplanationInput.Line(elsewhere.InternetId), token)).Refusal.Should().Match(DoesNotFit, "a record pays a line of its own pool");
        (await explaining.ExplainAsync([shop], ExplanationInput.Line(int.MaxValue), token)).Should().Be(ChangeResult.Gone);
        (await explaining.ExplainAsync([shop], ExplanationInput.Plots(new RecordShareInput(home.FoodId), new RecordShareInput(int.MaxValue)), token)).Should().Be(ChangeResult.Gone);
        (await explaining.ExplainAsync([int.MaxValue], ExplanationInput.Of(RecordExplanation.Transfer), token)).Should().Be(ChangeResult.Gone);

        (await ExplanationAsync(shop, token)).Should().Be((RecordExplanation.None, null));
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Income, null));
        changes.Should().Be(0);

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
            var explain = () => explaining.ExplainAsync([shop], said, token);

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
        var explaining = services.GetRequiredService<ExplainingService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var grocer = await NewRecordAsync(home.BankAccountId, new DateOnly(2026, 11, 12), "CORNER GROCER", -4.34m, token);
        var cafe = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "RIVER CAFE", -17m, token);
        var books = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 2, 3), "HILL BOOKSHOP", -12.99m, token);
        var pay = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 25), "A MADE-UP EMPLOYER", 2400m, token);

        (await recordQueries.GetUnexplainedCountAsync(home.PoolId, token)).Should().Be(3, "money in is income and waits for nobody");
        (await recordQueries.GetPoolRecordsAsync(home.PoolId, new RecordFilter { IsUnexplained = true }, token)).Select(record => record.Id).Should().Equal(books, cafe, grocer);

        // Income fits the money in alone, which is income already, and plots fit all four.
        (await explaining.ExplainAsync([grocer, cafe, pay], ExplanationInput.Of(RecordExplanation.Income), token)).Outcome.Should().Be(ChangeOutcome.Refused);
        (await recordQueries.GetUnexplainedCountAsync(home.PoolId, token)).Should().Be(3);

        (await explaining.ExplainAsync([grocer, cafe], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token)).Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Stored, Changed = 2, Left = 0 });

        (await recordQueries.GetUnexplainedCountAsync(home.PoolId, token)).Should().Be(1);
        (await recordQueries.GetPoolRecordsAsync(home.PoolId, new RecordFilter { IsUnexplained = true }, token)).Should().ContainSingle().Which.Description.Should().Be("HILL BOOKSHOP");
        (await ExplanationAsync(cafe, token)).Should().Be((RecordExplanation.Plots, null));

        // A commitment is the line of money out: the one it fits takes it, and the answer counts the others.
        (await explaining.ExplainAsync([books, pay, int.MaxValue], ExplanationInput.Line(home.InternetId), token)).Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Stored, Changed = 1, Left = 2 });
        (await ExplanationAsync(books, token)).Should().Be((RecordExplanation.Line, home.InternetId));
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Income, null));
    }

    [Fact]
    public async Task ARecord_IsOfferedTheLineItLooksLike_AndTheOffersThatAreAcceptedExplainIt()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var elsewhere = await NewHouseholdAsync(user.Id, token);
        var explaining = services.GetRequiredService<ExplainingService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var bill = await NewRecordAsync(home.BankAccountId, new DateOnly(2026, 11, 20), "A MADE-UP NETWORK", -32m, token);
        var dearerBill = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -33.5m, token);
        var shop = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -4.34m, token);
        var pay = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 25), "A MADE-UP EMPLOYER", 2400m, token);

        var offers = await recordQueries.GetLineOffersAsync(home.PoolId, token);

        offers.Select(offer => (offer.RecordId, offer.LineName, offer.IsSure)).Should().Equal((pay, "Salary", true), (dearerBill, "Internet", false), (bill, "Internet", true));
        offers[1].Should().BeEquivalentTo(new { Description = "A MADE-UP NETWORK", Amount = new Money(-33.5m, "GBP"), LineId = home.InternetId, Planned = new Money(32m, "GBP") });
        (await ExplanationAsync(bill, token)).Should().Be((RecordExplanation.None, null), "an offer changes nothing");

        // The shop is given a line it was not offered, which is the user's to say; a line of another pool is not.
        var accepted = await explaining.ExplainByLinesAsync(new Dictionary<int, int> { [bill] = home.InternetId, [pay] = home.SalaryId, [shop] = home.InternetId, [dearerBill] = elsewhere.InternetId }, token);

        accepted.Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Stored, Changed = 3, Left = 1 });

        (await ExplanationAsync(bill, token)).Should().Be((RecordExplanation.Line, home.InternetId));
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Line, home.SalaryId));
        (await ExplanationAsync(shop, token)).Should().Be((RecordExplanation.Line, home.InternetId));
        (await ExplanationAsync(dearerBill, token)).Should().Be((RecordExplanation.None, null));
        (await recordQueries.GetLineOffersAsync(home.PoolId, token)).Should().ContainSingle().Which.RecordId.Should().Be(dearerBill);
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
        var explaining = services.GetRequiredService<ExplainingService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var lastMonth = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3);
        var gym = new List<int>();

        // Three payments a month apart, the last one three days ago, a shop of no regular day, and a
        // payment that looks like the planned bill.
        foreach (var monthsBack in new[] { 2, 1, 0 })
        {
            gym.Add(await NewRecordAsync(home.BankAccountId, lastMonth.AddMonths(-monthsBack), $"A MADE-UP GYM REF {monthsBack + 10}", -40m, token));
            await NewRecordAsync(home.BankAccountId, lastMonth.AddMonths(-monthsBack), "A MADE-UP NETWORK", -32m, token);
        }

        await NewRecordAsync(home.BankAccountId, lastMonth.AddDays(-1), "CORNER GROCER", -4.34m, token);
        await explaining.ExplainAsync([gym[0]], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token);

        var repeat = (await recordQueries.GetRepeatsAsync(home.PoolId, token)).Should().ContainSingle("the bill has its line, and the shop came once").Which;

        repeat.Should().BeEquivalentTo(new { Kind = PlannedLineKind.Commitment, Words = "A MADE-UP GYM REF", Amount = 40m, Currency = "GBP", IntervalMonths = 1, PlotId = (int?)home.FoodId });
        repeat.Records.Select(record => record.Id).Should().Equal(gym);
        (await strangerServices.GetRequiredService<RecordQueries>().GetRepeatsAsync(home.PoolId, token)).Should().BeEmpty("the pool is not shared with them");

        await explaining.ExplainAsync(gym, ExplanationInput.Line(home.InternetId), token);

        (await recordQueries.GetRepeatsAsync(home.PoolId, token)).Should().BeEmpty("the records pay a line now");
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
        var shop = await NewRecordAsync(shared.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -4.34m, token);
        var transfer = ExplanationInput.Of(RecordExplanation.Transfer);

        (await viewerServices.GetRequiredService<ExplainingService>().ExplainAsync([shop], transfer, token)).Should().Be(ChangeResult.Gone);
        (await strangerServices.GetRequiredService<ExplainingService>().ExplainAsync([shop], transfer, token)).Should().Be(ChangeResult.Gone);
        (await viewerServices.GetRequiredService<ExplainingService>().ExplainByLinesAsync(new Dictionary<int, int> { [shop] = shared.InternetId }, token)).Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Gone, Changed = 0, Left = 1 });
        (await editorServices.GetRequiredService<ExplainingService>().ExplainAsync([shop], ExplanationInput.Plots(new RecordShareInput(ownersOwn.FoodId)), token)).Should().Be(ChangeResult.Gone, "a plot of a pool the editor has no part in is not there for them");

        (await ExplanationAsync(shop, token)).Should().Be((RecordExplanation.None, null));
        (await strangerServices.GetRequiredService<RecordQueries>().GetUnexplainedCountAsync(shared.PoolId, token)).Should().Be(0);
        (await strangerServices.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(shared.PoolId, new RecordFilter { IsUnexplained = true }, token)).Should().BeEmpty();
        (await strangerServices.GetRequiredService<RecordQueries>().GetLineOffersAsync(shared.PoolId, token)).Should().BeEmpty();
        (await viewerServices.GetRequiredService<RecordQueries>().GetUnexplainedCountAsync(shared.PoolId, token)).Should().Be(1);

        await editorServices.GetRequiredService<ExplainingService>().ExplainAsync([shop], ExplanationInput.Plots(new RecordShareInput(shared.FoodId)), token);
        (await ExplanationAsync(shop, token)).Should().Be((RecordExplanation.Plots, null));

        // The owner gives it to a plot of a pool the viewer does not see: the viewer sees the record without that share.
        await ownerServices.GetRequiredService<ExplainingService>().ExplainAsync([shop], ExplanationInput.Plots(new RecordShareInput(shared.FoodId), new RecordShareInput(ownersOwn.FoodId)), token);

        var seen = (await viewerServices.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(shared.PoolId, new RecordFilter { Month = _january }, token)).Single();
        seen.Shares.Select(share => (share.PlotId, share.Amount)).Should().Equal((shared.FoodId, -2.17m));
        seen.HasPartElsewhere.Should().BeTrue("the rest is in a pool the viewer has no access to, and no more is said of it");

        var forOwner = (await ownerServices.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(shared.PoolId, new RecordFilter { Month = _january }, token)).Single();
        forOwner.Shares.Select(share => share.Amount).Should().BeEquivalentTo([-2.17m, -2.17m]);
        forOwner.HasPartElsewhere.Should().BeFalse();
    }

    [Fact]
    public async Task ARuleAskedForWithAnExplanation_IsJoinedAndRunInTheSameChange_WhichTellsOnce()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var explaining = services.GetRequiredService<ExplainingService>();
        var first = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER 0001", -4.34m, token);
        var second = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 19), "CORNER GROCER 0002", -9.10m, token);
        var cafe = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "RIVER CAFE", -17m, token);
        var toFood = ExplanationInput.Plots(new RecordShareInput(home.FoodId)) with { RuleText = " corner grocer " };
        List<ChangeNotice> notices = [];
        services.GetRequiredService<ChangeNotifier>().Changed += notices.Add;

        (await explaining.ExplainAsync([first], toFood, token)).Should().Be(ChangeResult.Stored);

        (await ExplanationAsync(second, token)).Should().Be((RecordExplanation.Plots, null), "the rule was run, and found the record with the same words");
        (await services.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(home.PoolId, token)).Rules.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Contains = "corner grocer", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, Plot = new { Id = home.FoodId } });
        notices.Should().ContainSingle("one change is one notice").Which.PoolIds.Should().Equal(home.PoolId);
        notices[0].Kinds.Should().Equal(DataChange.Records);

        (await explaining.ExplainAsync([first], toFood, token)).Should().Be(ChangeResult.Unchanged, "the record is as said and the rule has the words");
        notices.Should().ContainSingle();

        // Words that cannot be a rule's refuse the whole: the record is not explained either.
        (await explaining.ExplainAsync([cafe], ExplanationInput.Of(RecordExplanation.Transfer) with { RuleText = " , " }, token)).Refusal.Should().Match("*words to look for*");
        (await ExplanationAsync(cafe, token)).Should().Be((RecordExplanation.None, null));
        notices.Should().ContainSingle();

        // A rule that would lead nowhere, or to several plots, is what no dialog sends.
        var toTwoPlots = () => explaining.ExplainAsync([cafe], ExplanationInput.Plots(new RecordShareInput(home.FoodId), new RecordShareInput(home.BillsId)) with { RuleText = "cafe" }, token);
        var toNothing = () => explaining.ExplainAsync([cafe], ExplanationInput.Of(RecordExplanation.None) with { RuleText = "cafe" }, token);

        await toTwoPlots.Should().ThrowAsync<ArgumentException>();
        await toNothing.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task PlanThis_MakesTheLine_GivesItTheRecords_AndJoinsTheRule_AsOneChange()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var explaining = services.GetRequiredService<ExplainingService>();
        var gym = await NewGymRecordsAsync(home.BankAccountId, token);
        var later = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 4, 3), "A MADE-UP GYM REF 13", -40m, token);

        // One of the three was given to a plot by hand, which a line made of it takes the place of.
        await explaining.ExplainAsync([gym[0].Id], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token);
        gym[0] = gym[0] with { Explanation = RecordExplanation.Plots };

        List<ChangeNotice> notices = [];
        services.GetRequiredService<ChangeNotifier>().Changed += notices.Add;

        var planned = await explaining.PlanAsync(home.PoolId, GymPlan(home, gym, "a made-up gym"), token);

        planned.IsStored.Should().BeTrue();
        var lineId = TestChanges.MadeIdOf(planned);

        foreach (var record in gym)
        {
            (await ExplanationAsync(record.Id, token)).Should().Be((RecordExplanation.Line, lineId));
        }

        (await ExplanationAsync(later, token)).Should().Be((RecordExplanation.Line, lineId), "the rule that was joined found the record that came after");

        var notice = notices.Should().ContainSingle("the line, its records and its rule are one change").Subject;
        notice.Kinds.Should().BeEquivalentTo([DataChange.Plan, DataChange.Records]);
        notice.PoolIds.Should().Equal(home.PoolId);

        await using var context = database.CreateContext();

        (await context.PlannedLines.AsNoTracking().Include(line => line.Shares).SingleAsync(line => line.Id == lineId, token)).Should().BeEquivalentTo(new { PoolId = home.PoolId, Kind = PlannedLineKind.Commitment, Name = "Gym", Amount = 40m, IntervalMonths = 1 });
        (await context.RecordShares.CountAsync(share => share.RecordId == gym[0].Id, token)).Should().Be(0, "a record that pays a line goes where the line goes");
        (await context.RecordRules.AsNoTracking().SingleAsync(rule => rule.PoolId == home.PoolId, token)).Should().BeEquivalentTo(new { Contains = "a made-up gym", Direction = RecordDirection.Out, Explanation = RecordExplanation.Line, PlannedLineId = (int?)lineId });
    }

    [Fact]
    public async Task PlanThis_WhenARecordWasChangedMeanwhile_IsRefusedAsAWhole_AndLeavesNoLineAndNoRule()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var home = await NewHouseholdAsync(user.Id, token);
        var gym = await NewGymRecordsAsync(home.BankAccountId, token);

        // The line is added, and before its records are given to it a second window says that one is a transfer.
        var meanwhile = new BeforeCommand(BeforeCommand.Updates("Records"), () => otherWindow.GetRequiredService<ExplainingService>().ExplainAsync([gym[1].Id], ExplanationInput.Of(RecordExplanation.Transfer), token));
        await using var services = database.CreateServicesFor(user, meanwhile);
        var notices = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += _ => notices++;

        var planned = await services.GetRequiredService<ExplainingService>().PlanAsync(home.PoolId, GymPlan(home, gym, "a made-up gym"), token);

        planned.Should().Be(ChangeResult.ChangedMeanwhile);
        meanwhile.Matches.Should().BeGreaterThan(0, "the second window's change came between the line and its records");
        notices.Should().Be(0);
        (await ExplanationAsync(gym[0].Id, token)).Should().Be((RecordExplanation.None, null), "a record that was taken is given back with the rest");
        (await ExplanationAsync(gym[1].Id, token)).Should().Be((RecordExplanation.Transfer, null));
        (await ExplanationAsync(gym[2].Id, token)).Should().Be((RecordExplanation.None, null));

        await using var context = database.CreateContext();

        (await context.PlannedLines.Where(line => line.PoolId == home.PoolId).Select(line => line.Name).ToListAsync(token)).Should().BeEquivalentTo(["Salary", "Internet"], "no line is left behind");
        (await context.RecordRules.AnyAsync(rule => rule.PoolId == home.PoolId, token)).Should().BeFalse("and no rule");
    }

    [Fact]
    public async Task PlanThis_TakesARecordThatWasGivenANoteMeanwhile_AndIsRefusedForWhatCannotBeALine()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        await using var strangerServices = await database.SignInNewUserAsync(token);
        var home = await NewHouseholdAsync(user.Id, token);
        var gym = await NewGymRecordsAsync(home.BankAccountId, token);

        // A note written meanwhile refuses nothing: what the line expects of a record is what it was said to be.
        var meanwhile = new BeforeCommand(BeforeCommand.Updates("Records"), () => otherWindow.GetRequiredService<RecordService>().SetNoteAsync(gym[1].Id, "The yearly fee is in it", token));
        await using var services = database.CreateServicesFor(user, meanwhile);
        var explaining = services.GetRequiredService<ExplainingService>();

        (await explaining.PlanAsync(home.PoolId, GymPlan(home, gym) with { Line = GymPlan(home, gym).Line with { Name = "  " } }, token)).Refusal.Should().Match("*line name*");
        (await explaining.PlanAsync(home.PoolId, GymPlan(home, gym) with { Kind = PlannedLineKind.Income }, token)).Refusal.Should().Match("*income*no shares*");
        (await explaining.PlanAsync(home.PoolId, GymPlan(home, gym, " , "), token)).Refusal.Should().Match("*words to look for*");
        (await strangerServices.GetRequiredService<ExplainingService>().PlanAsync(home.PoolId, GymPlan(home, gym), token)).Should().Be(ChangeResult.Gone);
        meanwhile.Matches.Should().Be(0, "nothing was written so far");

        var planned = await explaining.PlanAsync(home.PoolId, GymPlan(home, gym), token);

        planned.IsStored.Should().BeTrue();
        meanwhile.Matches.Should().BeGreaterThan(0);
        (await ExplanationAsync(gym[1].Id, token)).Should().Be((RecordExplanation.Line, TestChanges.MadeIdOf(planned)));

        var withNoRecords = () => explaining.PlanAsync(home.PoolId, GymPlan(home, []), token);

        await withNoRecords.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AnOfferAcceptedLate_LeavesTheRecordThatWasExplainedMeanwhile()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var home = await NewHouseholdAsync(user.Id, token);
        var bill = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -32m, token);
        var pay = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 25), "A MADE-UP EMPLOYER", 2400m, token);

        // The offers were made of the records as they were: before they are written, the bill is said to be a transfer.
        var meanwhile = new BeforeCommand(BeforeCommand.Updates("Records"), () => otherWindow.GetRequiredService<ExplainingService>().ExplainAsync([bill], ExplanationInput.Of(RecordExplanation.Transfer), token));
        await using var services = database.CreateServicesFor(user, meanwhile);

        var accepted = await services.GetRequiredService<ExplainingService>().ExplainByLinesAsync(new Dictionary<int, int> { [bill] = home.InternetId, [pay] = home.SalaryId }, token);

        accepted.Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Stored, Changed = 1, Left = 1 });
        meanwhile.Matches.Should().BeGreaterThan(0);
        (await ExplanationAsync(bill, token)).Should().Be((RecordExplanation.Transfer, null), "what was said by hand meanwhile stays");
        (await ExplanationAsync(pay, token)).Should().Be((RecordExplanation.Line, home.SalaryId));
    }

    // Three payments a month apart that nobody said anything of, as something that repeats was seen with them.
    private async Task<List<RepeatedRecord>> NewGymRecordsAsync(int accountId, CancellationToken token)
    {
        List<RepeatedRecord> gym = [];

        foreach (var month in new[] { 1, 2, 3 })
        {
            var day = new DateOnly(2027, month, 3);

            gym.Add(new RepeatedRecord(await NewRecordAsync(accountId, day, $"A MADE-UP GYM REF {month + 9}", -40m, token), day, -40m, RecordExplanation.None));
        }

        return gym;
    }

    // What "Plan this" sends for those records: a commitment out of Bills every month, with a rule where words are given.
    private static PlanInput GymPlan(Household home, IReadOnlyList<RepeatedRecord> records, string? ruleText = null) => new()
    {
        Kind = PlannedLineKind.Commitment,
        Line = new PlannedLineInput { Name = "Gym", Amount = 40m, Currency = "GBP", StartsOn = new DateOnly(2027, 4, 3), IntervalMonths = 1, Shares = [new PlannedShareInput(home.BillsId)] },
        Records = records,
        RuleText = ruleText
    };

    // A pool in pounds with two plots, a salary, a commitment for the internet out of Bills, and an account.
    private async Task<Household> NewHouseholdAsync(int ownerId, CancellationToken token, params (int UserId, PoolRole Role)[] members)
    {
        var food = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var bills = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var salary = new PlannedLine { Kind = PlannedLineKind.Income, Name = "Salary", Amount = 2400m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 25), IntervalMonths = 1, CreatedAt = _now };
        var internet = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Internet", Amount = 32m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 22), IntervalMonths = 1, CreatedAt = _now };
        internet.Shares.Add(new PlannedLineShare { Plot = bills });
        var account = new BankAccount { Name = "Current", Currency = "GBP", StatedOn = new DateOnly(2026, 12, 31), CreatedAt = _now };
        var pool = new Pool { OwnerId = ownerId, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.AddRange([food, bills]);
        pool.Lines.AddRange([salary, internet]);
        pool.BankAccounts.Add(account);
        pool.Members.AddRange(members.Select(member => new PoolMember { UserId = member.UserId, Role = member.Role, AddedAt = _now }));

        await using var context = database.CreateContext();

        context.Add(pool);
        await context.SaveChangesAsync(token);

        return new Household(pool.Id, account.Id, food.Id, bills.Id, salary.Id, internet.Id);
    }

    // A record as a statement or a hand leaves it: money in as income, and money out not explained.
    private async Task<int> NewRecordAsync(int accountId, DateOnly date, string description, decimal amount, CancellationToken token)
    {
        var record = new Record { BankAccountId = accountId, Date = date, Description = description, Amount = amount, Explanation = amount > 0 ? RecordExplanation.Income : RecordExplanation.None, CreatedAt = _now };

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

    private sealed record Household(int PoolId, int BankAccountId, int FoodId, int BillsId, int SalaryId, int InternetId);
}