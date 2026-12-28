namespace Allotment.Tests.Services;

/// <summary>
/// Which records <see cref="RecordQueries.GetPoolRecordsAsync(int, RecordFilter, CancellationToken)"/> gives:
/// a month's, every month's or the unexplained, money in or money out, and of these the ones a search finds.
/// </summary>
public class RecordFilterTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public async Task AFilter_GivesAMonth_EveryMonth_OrTheUnexplained_TheNewestFirst()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var explaining = services.GetRequiredService<ExplainingService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var grocer = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -41.20m, token);
        var network = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -32m, token);
        var cafe = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 2, 3), "RIVER CAFE", -6.50m, token);
        var pay = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 2, 25), "A MADE-UP EMPLOYER", 2400m, token);

        await explaining.ExplainAsync([network], ExplanationInput.Line(home.InternetId), token);

        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Month = _january }, token)).Should().Equal(network, grocer);
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter(), token)).Should().Equal(pay, cafe, network, grocer);
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { IsUnexplained = true }, token)).Should().Equal(cafe, grocer);
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Month = _january, IsUnexplained = true }, token)).Should().Equal(grocer);
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Month = new Month(2027, 3) }, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task ASearch_FindsEachWord_InTheDescription_TheNote_TheLine_OrThePlot_WhateverTheCaseAndTheAccents()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var explaining = services.GetRequiredService<ExplainingService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var water = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 10), "Vymyslená vodáreň a.s. - Trvalý príkaz - VS 0001", -30m, token);
        var grocer = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -41.20m, token);
        var network = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -32m, token);
        var cafe = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 2, 3), "RIVER CAFE", -6.50m, token);

        await services.GetRequiredService<RecordService>().SetNoteAsync(cafe, "With the neighbours", token);
        await explaining.ExplainAsync([network], ExplanationInput.Line(home.InternetId), token);
        await explaining.ExplainAsync([grocer], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token);

        (await FoundAsync(recordQueries, home.PoolId, "vodaren", token)).Should().Equal(water);
        (await FoundAsync(recordQueries, home.PoolId, "PRIKAZ  vymyslena", token)).Should().Equal([water], "each word is looked for by itself");
        (await FoundAsync(recordQueries, home.PoolId, "vodaren grocer", token)).Should().BeEmpty("a record has every word");
        (await FoundAsync(recordQueries, home.PoolId, "neighbours", token)).Should().Equal(cafe);
        (await FoundAsync(recordQueries, home.PoolId, "internet", token)).Should().Equal(network);
        (await FoundAsync(recordQueries, home.PoolId, "food", token)).Should().Equal(grocer);
        (await FoundAsync(recordQueries, home.PoolId, "made-up", token)).Should().Equal(network);
        (await FoundAsync(recordQueries, home.PoolId, "O%R", token)).Should().BeEmpty("a sign that stands for anything in the database is a sign here");
        (await FoundAsync(recordQueries, home.PoolId, "   ", token)).Should().Equal(cafe, network, grocer, water);

        // A search looks among what the filter asks for: a month, or the unexplained.
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Month = _january, Search = "r" }, token)).Should().Equal(network, grocer, water);
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { IsUnexplained = true, Search = "r" }, token)).Should().Equal(cafe, water);
    }

    [Fact]
    public async Task ASearch_FindsByAPlot_TheRecordsGivenToIt_AndThoseThatPayACommitmentOutOfIt()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (strangerServices, stranger) = await database.CreateServicesForNewUserAsync(token);
        await using var strangerDisposal = strangerServices;
        var home = await NewHouseholdAsync(user.Id, token);
        var theirs = await NewHouseholdAsync(stranger.Id, token, plotName: "Holiday");
        var explaining = services.GetRequiredService<ExplainingService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var grocer = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -41.20m, token);
        var market = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 14), "FOOD MARKET", -12m, token);
        var network = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -32m, token);
        var cafe = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 2, 3), "RIVER CAFE", -6.50m, token);

        await explaining.ExplainAsync([grocer, cafe], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token);
        await explaining.ExplainAsync([network], ExplanationInput.Line(home.InternetId), token);

        await using (var context = database.CreateContext())
        {
            context.Add(new RecordShare { RecordId = market, PlotId = theirs.FoodId });
            await context.SaveChangesAsync(token);
        }

        (await FoundAsync(recordQueries, home.PoolId, "plot:food", token)).Should().Equal([cafe, grocer], "a record with the word in its description is not of the plot");
        (await FoundAsync(recordQueries, home.PoolId, "PLOT:Foo", token)).Should().Equal(cafe, grocer);
        (await FoundAsync(recordQueries, home.PoolId, "plot:bills", token)).Should().Equal([network], "it pays a commitment that goes out of the plot");
        (await FoundAsync(recordQueries, home.PoolId, "plot:food grocer", token)).Should().Equal(grocer);
        (await FoundAsync(recordQueries, home.PoolId, "plot:food > 10", token)).Should().Equal(grocer);
        (await FoundAsync(recordQueries, home.PoolId, "plot:food plot:bills", token)).Should().BeEmpty("a record is given to each plot named");
        (await FoundAsync(recordQueries, home.PoolId, "plot:holiday", token)).Should().BeEmpty("a plot of a pool the user does not see is not found by its name");
        (await FoundAsync(recordQueries, home.PoolId, "plot:nothing", token)).Should().BeEmpty();
        (await FoundAsync(recordQueries, home.PoolId, "plot:", token)).Should().HaveCount(4, "a search half typed asks for nothing");
    }

    // What a link from a figure asks for (D59): the plot by its id, so the records are those the figure
    // counted, whatever another plot is called. By its name a plot is found with every plot called so.
    [Fact]
    public async Task AFilter_GivesTheRecordsOfAPlotByItsId_WhichAreItsOwn_WhateverAnotherPlotIsCalled()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (strangerServices, stranger) = await database.CreateServicesForNewUserAsync(token);
        await using var strangerDisposal = strangerServices;
        var home = await NewHouseholdAsync(user.Id, token);
        var away = await NewHouseholdAsync(user.Id, token);
        var theirs = await NewHouseholdAsync(stranger.Id, token, plotName: "Holiday");
        var explaining = services.GetRequiredService<ExplainingService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var stray = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 5), "A MADE-UP SHOP", -5m, token);
        var grocer = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -41.20m, token);
        var network = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -32m, token);
        var market = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 2, 3), "RIVER MARKET", -30m, token);
        var picnic = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 2, 10), "A MADE-UP BAKERY", -18m, token);
        int billsId;

        // Both pools have a plot called Food, and the market's record is shared between the two.
        await explaining.ExplainAsync([grocer], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token);
        await explaining.ExplainAsync([picnic], ExplanationInput.Plots(new RecordShareInput(away.FoodId)), token);
        await explaining.ExplainAsync([market], ExplanationInput.Plots(new RecordShareInput(home.FoodId, 2), new RecordShareInput(away.FoodId, 1)), token);
        await explaining.ExplainAsync([network], ExplanationInput.Line(home.InternetId), token);

        await using (var context = database.CreateContext())
        {
            context.Add(new RecordShare { RecordId = stray, PlotId = theirs.FoodId });
            await context.SaveChangesAsync(token);

            billsId = await context.Plots.Where(plot => plot.PoolId == home.PoolId && plot.Name == "Bills").Select(plot => plot.Id).SingleAsync(token);
        }

        Task<List<int>> OfPlotAsync(int plotId, string? search = null, Month? month = null) =>
            IdsAsync(recordQueries, home.PoolId, new RecordFilter { PlotId = plotId, Search = search, Month = month }, token);

        (await FoundAsync(recordQueries, home.PoolId, "plot:food", token)).Should().Equal([picnic, market, grocer], "by its name the plot is found with the one that is called the same");
        (await OfPlotAsync(home.FoodId)).Should().Equal([market, grocer], "a record shared between two plots is of each of them");
        (await OfPlotAsync(away.FoodId)).Should().Equal([picnic, market], "a plot of another pool the user sees, by the records of this pool");
        (await OfPlotAsync(billsId)).Should().Equal([network], "it pays a commitment that goes out of the plot");
        (await OfPlotAsync(home.FoodId, "date:2027-02")).Should().Equal(market);
        (await OfPlotAsync(home.FoodId, "grocer")).Should().Equal([grocer], "a search that is typed narrows the plot's records further");
        (await OfPlotAsync(home.FoodId, "plot:food")).Should().Equal(market, grocer);
        (await OfPlotAsync(home.FoodId, month: _january)).Should().Equal(grocer);
        (await OfPlotAsync(theirs.FoodId)).Should().BeEmpty("a plot of a pool the user does not see is not found by its id either");
        (await OfPlotAsync(int.MaxValue)).Should().BeEmpty();
        (await IdsAsync(strangerServices.GetRequiredService<RecordQueries>(), home.PoolId, new RecordFilter { PlotId = home.FoodId }, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task TheRecordsOfAPool_AreCounted_ByTheLineEachPays_AndByThePlotEachIsGivenTo()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        await using var strangerServices = await database.SignInNewUserAsync(token);
        var home = await NewHouseholdAsync(user.Id, token);
        var explaining = services.GetRequiredService<ExplainingService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();

        var grocer = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -41.20m, token);
        var cafe = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 14), "RIVER CAFE", -6.50m, token);
        var network = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -32m, token);
        var pay = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 25), "A MADE-UP EMPLOYER", 2400m, token);
        await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 28), "HILL BOOKSHOP", -12.99m, token);

        await explaining.ExplainAsync([grocer, cafe], ExplanationInput.Plots(new RecordShareInput(home.FoodId)), token);
        await explaining.ExplainAsync([network], ExplanationInput.Line(home.InternetId), token);
        await explaining.ExplainAsync([pay], ExplanationInput.Line(home.SalaryId), token);

        var ruleService = services.GetRequiredService<RecordRuleService>();
        await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "made-up network", Explanation = RecordExplanation.Line, PlannedLineId = home.InternetId }, token);
        await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "grocer", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = home.FoodId }, token);
        await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "refund", Direction = RecordDirection.In, Explanation = RecordExplanation.Plots, PlotId = home.FoodId }, token);

        var uses = await recordQueries.GetUsesAsync(home.PoolId, token);

        uses.RulesOfLine(home.InternetId).Should().Be(1);
        uses.RulesOfLine(home.SalaryId).Should().Be(0, "a line with no rule is not in it");
        uses.RulesOfPlot(home.FoodId).Should().Be(2);
        uses.ByLine.Should().BeEquivalentTo(new Dictionary<int, int> { [home.InternetId] = 1, [home.SalaryId] = 1 });
        uses.ByPlot.Should().BeEquivalentTo(new Dictionary<int, int> { [home.FoodId] = 2 });
        uses.OfPlot(home.FoodId).Should().Be(2);
        uses.OfLine(home.InternetId).Should().Be(1);
        uses.OfLine(-1).Should().Be(0, "a line with no record is not in it");

        var forStranger = await strangerServices.GetRequiredService<RecordQueries>().GetUsesAsync(home.PoolId, token);

        forStranger.ByLine.Should().BeEmpty();
        forStranger.ByPlot.Should().BeEmpty();
        forStranger.RulesByLine.Should().BeEmpty();
        forStranger.RulesByPlot.Should().BeEmpty();
    }

    [Fact]
    public async Task ASearch_FindsByAnAccount_TheRecordsOfThatAccountAlone()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var card = new BankAccount { PoolId = home.PoolId, Name = "Credit Card", Currency = "GBP", StatedOn = new DateOnly(2026, 12, 31), CreatedAt = _now };

        await using (var context = database.CreateContext())
        {
            context.Add(card);
            await context.SaveChangesAsync(token);
        }

        var grocer = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -41.20m, token);
        var bookshop = await NewRecordAsync(card.Id, new DateOnly(2027, 1, 14), "HILL BOOKSHOP", -12.99m, token);
        var weekly = await NewRecordAsync(card.Id, new DateOnly(2027, 1, 16), "CURRENT AFFAIRS WEEKLY", -3.50m, token);
        var paid = await NewRecordAsync(card.Id, new DateOnly(2027, 1, 20), "PAYMENT RECEIVED - THAN", 120.50m, token);

        (await FoundAsync(recordQueries, home.PoolId, "account:credit-card", token)).Should().Equal(paid, weekly, bookshop);
        (await FoundAsync(recordQueries, home.PoolId, "ACCOUNT:Card", token)).Should().Equal(paid, weekly, bookshop);
        (await FoundAsync(recordQueries, home.PoolId, RecordSearch.AccountTerm(card.Name), token)).Should().Equal(paid, weekly, bookshop);
        (await FoundAsync(recordQueries, home.PoolId, "account:current", token)).Should().Equal([grocer], "a record with the word in its description is not of the account");
        (await FoundAsync(recordQueries, home.PoolId, "account:card > 100", token)).Should().Equal(paid);
        (await FoundAsync(recordQueries, home.PoolId, "account:card bookshop", token)).Should().Equal(bookshop);
        (await FoundAsync(recordQueries, home.PoolId, "account:card account:current", token)).Should().BeEmpty("a record is of one account");
        (await FoundAsync(recordQueries, home.PoolId, "account:savings", token)).Should().BeEmpty();
        (await FoundAsync(recordQueries, home.PoolId, "account:", token)).Should().HaveCount(4, "a search half typed asks for nothing");

        // A month or a year a search names, alone and with an account.
        var earlier = await NewRecordAsync(card.Id, new DateOnly(2026, 12, 30), "HILL BOOKSHOP", -8m, token);

        (await FoundAsync(recordQueries, home.PoolId, "date:2027", token)).Should().Equal(paid, weekly, bookshop, grocer);
        (await FoundAsync(recordQueries, home.PoolId, "date:2026", token)).Should().Equal(earlier);
        (await FoundAsync(recordQueries, home.PoolId, "date:2026-12 bookshop", token)).Should().Equal(earlier);
        (await FoundAsync(recordQueries, home.PoolId, "bookshop account:card date:2027-01", token)).Should().Equal(bookshop);
        (await FoundAsync(recordQueries, home.PoolId, "date:2027 date:2027-02", token)).Should().BeEmpty("a record is of a day in each");
        (await FoundAsync(recordQueries, home.PoolId, "date:soon", token)).Should().HaveCount(5, "a search half typed asks for nothing");
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Direction = RecordDirection.In, Search = "account:card" }, token)).Should().Equal(paid);
    }

    [Fact]
    public async Task ASearch_FindsAnAmount_WhicheverWayTheMoneyWent()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var grocer = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -41.20m, token);
        var refund = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 14), "CORNER GROCER, REFUND", 41.20m, token);
        var numbered = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK 41", -32m, token);
        var nothing = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 25), "A MADE-UP CARD, FEE WAIVED", 0m, token);

        (await FoundAsync(recordQueries, home.PoolId, "41.20", token)).Should().Equal(refund, grocer);
        (await FoundAsync(recordQueries, home.PoolId, "41,2", token)).Should().Equal(refund, grocer);
        (await FoundAsync(recordQueries, home.PoolId, "-41.20 refund", token)).Should().Equal(refund);
        (await FoundAsync(recordQueries, home.PoolId, "32", token)).Should().Equal(numbered);
        (await FoundAsync(recordQueries, home.PoolId, "41", token)).Should().Equal([numbered], "41.20 is another amount than 41");
        (await FoundAsync(recordQueries, home.PoolId, "99", token)).Should().BeEmpty();
        (await FoundAsync(recordQueries, home.PoolId, "grocer", token)).Should().Equal([refund, grocer], "a word that is no number finds no record by its amount, not even a row of nothing");
        (await FoundAsync(recordQueries, home.PoolId, "waived", token)).Should().Equal(nothing);
    }

    [Fact]
    public async Task AFilter_GivesMoneyInOrMoneyOutAlone_AndALimitFindsBySize_WhicheverWayTheMoneyWent()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var cafe = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 5), "RIVER CAFE", -6.50m, token);
        var grocer = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -41.20m, token);
        var refund = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 14), "CORNER GROCER, REFUND", 41.20m, token);
        var bookshop = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "HILL BOOKSHOP", -500m, token);
        var pay = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 2, 25), "A MADE-UP EMPLOYER", 2400m, token);

        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Direction = RecordDirection.In }, token)).Should().Equal(pay, refund);
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Direction = RecordDirection.Out }, token)).Should().Equal(bookshop, grocer, cafe);
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Direction = RecordDirection.Out, Month = _january, Search = "grocer" }, token)).Should().Equal(grocer);
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Direction = RecordDirection.In, IsUnexplained = true }, token)).Should().BeEmpty("money in starts as income");

        (await FoundAsync(recordQueries, home.PoolId, "> 41.20", token)).Should().Equal(pay, bookshop);
        (await FoundAsync(recordQueries, home.PoolId, ">=41,2", token)).Should().Equal(pay, bookshop, refund, grocer);
        (await FoundAsync(recordQueries, home.PoolId, "< 41.20", token)).Should().Equal(cafe);
        (await FoundAsync(recordQueries, home.PoolId, "<= 41.20", token)).Should().Equal(refund, grocer, cafe);
        (await FoundAsync(recordQueries, home.PoolId, "= 500", token)).Should().Equal(bookshop);
        (await FoundAsync(recordQueries, home.PoolId, "> 10 < 1000", token)).Should().Equal([bookshop, refund, grocer], "each limit must hold");
        (await FoundAsync(recordQueries, home.PoolId, "grocer > 10", token)).Should().Equal(refund, grocer);
        (await FoundAsync(recordQueries, home.PoolId, ">", token)).Should().Equal([pay, bookshop, refund, grocer, cafe], "a sign alone asks for nothing");
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Direction = RecordDirection.In, Search = "> 500" }, token)).Should().Equal(pay);
    }

    [Fact]
    public async Task OfEveryMonth_TheNewestAreGiven_AndASearchFindsAnOlderOne()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var oldest = await NewRecordAsync(home.BankAccountId, new DateOnly(2026, 1, 2), "HILL BOOKSHOP", -12.99m, token);

        await using (var context = database.CreateContext())
        {
            context.AddRange(Enumerable.Range(0, RecordQueries.MostShown).Select(day => new Record
            {
                BankAccountId = home.BankAccountId,
                Date = new DateOnly(2026, 2, 1).AddDays(day),
                Description = "CORNER GROCER",
                Amount = -4.34m,
                Explanation = RecordExplanation.None,
                CreatedAt = _now
            }));

            await context.SaveChangesAsync(token);
        }

        var all = await recordQueries.GetPoolRecordsAsync(home.PoolId, new RecordFilter(), token);
        all.Should().HaveCount(RecordQueries.MostShown);
        all.Select(record => record.Id).Should().NotContain(oldest);
        all.Select(record => record.Date).Should().BeInDescendingOrder();

        (await recordQueries.GetPoolRecordsAsync(home.PoolId, new RecordFilter { IsUnexplained = true }, token)).Should().HaveCount(RecordQueries.MostShown);
        (await FoundAsync(recordQueries, home.PoolId, "bookshop", token)).Should().Equal(oldest);
        (await IdsAsync(recordQueries, home.PoolId, new RecordFilter { Month = new Month(2026, 1) }, token)).Should().Equal(oldest);
    }

    [Fact]
    public async Task ARecord_ComesWithItsLinesPlots_AndNothingOfAPoolTheUserDoesNotSee()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (viewerServices, viewer) = await database.CreateServicesForNewUserAsync(token);
        await using var viewerDisposal = viewerServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var shared = await NewHouseholdAsync(owner.Id, token, (viewer.Id, PoolRole.Viewer));
        var ownersOwn = await NewHouseholdAsync(owner.Id, token, plotName: "Hidden");
        var network = await NewRecordAsync(shared.BankAccountId, new DateOnly(2027, 1, 20), "A MADE-UP NETWORK", -32m, token);
        var grocer = await NewRecordAsync(shared.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -41.20m, token);
        var ownerExplaining = ownerServices.GetRequiredService<ExplainingService>();
        var ownerQueries = ownerServices.GetRequiredService<RecordQueries>();
        var viewerQueries = viewerServices.GetRequiredService<RecordQueries>();

        // The line goes out of a plot of the shared pool and of one the viewer does not see.
        await using (var context = database.CreateContext())
        {
            context.Add(new PlannedLineShare { PlannedLineId = shared.InternetId, PlotId = ownersOwn.FoodId });
            await context.SaveChangesAsync(token);
        }

        await ownerExplaining.ExplainAsync([network], ExplanationInput.Line(shared.InternetId), token);
        await ownerExplaining.ExplainAsync([grocer], ExplanationInput.Plots(new RecordShareInput(shared.FoodId), new RecordShareInput(ownersOwn.FoodId)), token);

        var forOwner = (await ownerQueries.GetPoolRecordsAsync(shared.PoolId, new RecordFilter { Search = "network" }, token)).Should().ContainSingle().Which.Line!;
        forOwner.Plots.Select(plot => plot.Name).Should().BeEquivalentTo("Bills", "Hidden");
        forOwner.HasPlotElsewhere.Should().BeFalse();

        var forViewer = (await viewerQueries.GetPoolRecordsAsync(shared.PoolId, new RecordFilter { Search = "network" }, token)).Should().ContainSingle().Which.Line!;
        forViewer.Plots.Select(plot => plot.Name).Should().Equal("Bills");
        forViewer.HasPlotElsewhere.Should().BeTrue("the line goes out of a plot of a pool the viewer has no access to too, and no more is said of it");

        (await FoundAsync(ownerQueries, shared.PoolId, "hidden", token)).Should().Equal(grocer);
        (await FoundAsync(viewerQueries, shared.PoolId, "hidden", token)).Should().BeEmpty("a plot the user does not see is not found by its name");
        (await FoundAsync(viewerQueries, shared.PoolId, "food", token)).Should().Equal(grocer);
        (await FoundAsync(strangerServices.GetRequiredService<RecordQueries>(), shared.PoolId, "grocer", token)).Should().BeEmpty();
        (await IdsAsync(strangerServices.GetRequiredService<RecordQueries>(), shared.PoolId, new RecordFilter(), token)).Should().BeEmpty();
    }

    private static async Task<List<int>> IdsAsync(RecordQueries recordQueries, int poolId, RecordFilter filter, CancellationToken token) =>
        [.. (await recordQueries.GetPoolRecordsAsync(poolId, filter, token)).Select(record => record.Id)];

    private static Task<List<int>> FoundAsync(RecordQueries recordQueries, int poolId, string search, CancellationToken token) =>
        IdsAsync(recordQueries, poolId, new RecordFilter { Search = search }, token);

    // A pool in pounds with two plots, a salary, a commitment for the internet out of Bills, and an account.
    private async Task<Household> NewHouseholdAsync(int ownerId, CancellationToken token, (int UserId, PoolRole Role)? member = null, string plotName = "Food")
    {
        var food = new Plot { Name = plotName, StartsOn = _january, CreatedAt = _now };
        var bills = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var salary = new PlannedLine { Kind = PlannedLineKind.Income, Name = "Salary", Amount = 2400m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 25), IntervalMonths = 1, CreatedAt = _now };
        var internet = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Internet", Amount = 32m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 22), IntervalMonths = 1, CreatedAt = _now };
        internet.Shares.Add(new PlannedLineShare { Plot = bills });
        var account = new BankAccount { Name = "Current", Currency = "GBP", StatedOn = new DateOnly(2026, 12, 31), CreatedAt = _now };
        var pool = new Pool { OwnerId = ownerId, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.AddRange([food, bills]);
        pool.Lines.AddRange([salary, internet]);
        pool.BankAccounts.Add(account);

        if (member is { } added)
        {
            pool.Members.Add(new PoolMember { UserId = added.UserId, Role = added.Role, AddedAt = _now });
        }

        await using var context = database.CreateContext();

        context.Add(pool);
        await context.SaveChangesAsync(token);

        return new Household(pool.Id, account.Id, food.Id, salary.Id, internet.Id);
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

    private sealed record Household(int PoolId, int BankAccountId, int FoodId, int SalaryId, int InternetId);
}