using System.Text;

namespace Allotment.Tests.Services;

public class RecordRuleServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    // A made-up statement in the shape of Lloyds Bank's export of transactions.
    private static readonly byte[] _statement = Encoding.UTF8.GetBytes("""
        Transaction Date,Transaction Type,Sort Code,Account Number,Transaction Description,Debit Amount,Credit Amount,Balance
        14/01/2027,BP,'12-34-56,12345678,ROUND UP 0001,.66,,301.59
        13/01/2027,DEB,'12-34-56,12345678,CORNER GROCER,4.34,,302.25
        13/01/2027,BGC,'12-34-56,12345678,"A MADE-UP INSURER, REFUND",,10.62,306.59
        12/01/2027,DEB,'12-34-56,12345678,THE OTHER GROCER,17.00,,295.97
        """);

    [Fact]
    public async Task ARule_ExplainsWhatNobodyExplained_WhenItIsMade()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var ruleService = services.GetRequiredService<RecordRuleService>();
        var first = await NewRecordAsync(home.BankAccountId, new DateOnly(2026, 11, 12), "CORNER GROCER CD 0001", -4.34m, RecordExplanation.None, token);
        var second = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "Corner  Grocer", -9.10m, RecordExplanation.None, token);
        var saidBefore = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 13), "CORNER GROCER", -2m, RecordExplanation.Transfer, token);
        var cafe = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 14), "RIVER CAFE", -17m, RecordExplanation.None, token);
        var refund = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 15), "CORNER GROCER REFUND", 4.34m, RecordExplanation.Income, token);
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Records) ? 1 : 0;

        var rule = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "  corner grocer ", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = home.FoodId }, token), token);

        rule.Should().BeEquivalentTo(new { Contains = "corner grocer", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = (int?)home.FoodId });
        (await SharesAsync(first, token)).Should().Be((RecordExplanation.Plots, home.FoodId));
        (await SharesAsync(second, token)).Should().Be((RecordExplanation.Plots, home.FoodId));
        (await SharesAsync(saidBefore, token)).Should().Be((RecordExplanation.Transfer, null), "a rule never changes a record that is explained");
        (await SharesAsync(cafe, token)).Should().Be((RecordExplanation.None, null));
        (await SharesAsync(refund, token)).Should().Be((RecordExplanation.Income, null), "the rule is about money out");
        changes.Should().Be(1);

        // Money in that is still the income it started as is a rule's to take, as a transfer here.
        await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "refund", Direction = RecordDirection.In, Explanation = RecordExplanation.Transfer }, token);

        (await SharesAsync(refund, token)).Should().Be((RecordExplanation.Transfer, null));
        (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Rules.Select(found => (found.Contains, found.Plot?.Name)).Should().Equal(("corner grocer", "Food"), ("refund", null));
    }

    [Fact]
    public async Task TheSameWordsAgain_ChangeTheRuleThatIsThere()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var ruleService = services.GetRequiredService<RecordRuleService>();

        var first = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "A made-up network", Direction = RecordDirection.Out, Explanation = RecordExplanation.Transfer }, token), token);
        var again = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "a MADE-UP network", Direction = RecordDirection.Out, Explanation = RecordExplanation.Line, PlannedLineId = home.InternetId }, token), token);
        var otherWay = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "a made-up network", Direction = RecordDirection.In, Explanation = RecordExplanation.Transfer }, token), token);

        again.Id.Should().Be(first.Id);
        otherWay.Id.Should().NotBe(first.Id);

        var rules = (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Rules;

        rules.Should().HaveCount(2);
        rules.Single(rule => rule.Id == first.Id).Should().BeEquivalentTo(new { PoolId = home.PoolId, Contains = "A made-up network", Explanation = RecordExplanation.Line, Line = new NamedLine(home.InternetId, "Internet"), Plot = (NamedPlot?)null, IsElsewhere = false });

        await using var context = database.CreateContext();

        (await context.Set<RecordRule>().Where(rule => rule.PoolId == home.PoolId).Select(rule => rule.Position).ToListAsync(token)).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task WordsThatLeadWhereARuleLeads_JoinThatRule_AndLeaveTheRuleThatHadThem()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var ruleService = services.GetRequiredService<RecordRuleService>();
        var cafe = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 14), "RIVER CAFE 0001", -17m, RecordExplanation.None, token);
        RecordRuleInput ToFood(string contains, RecordDirection direction = RecordDirection.Out) => new() { Contains = contains, Direction = direction, Explanation = RecordExplanation.Plots, PlotId = home.FoodId };
        RecordRuleInput ToBills(string contains) => new() { Contains = contains, Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = home.BillsId };

        var food = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, ToFood("noodle bar"), token), token);
        var joined = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, ToFood(" River Cafe ,, corner grocer, NOODLE  BAR"), token), token);

        joined.Id.Should().Be(food.Id);
        joined.Contains.Should().Be("noodle bar, River Cafe, corner grocer");
        (await SharesAsync(cafe, token)).Should().Be((RecordExplanation.Plots, home.FoodId));

        // Words the rule has change nothing and tell nobody, and the other direction is another rule.
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += _ => changes++;

        (await ruleService.CreateAsync(home.PoolId, ToFood("CORNER GROCER"), token)).Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Unchanged, MadeId = (int?)food.Id });
        changes.Should().Be(0);
        (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Rules.Should().ContainSingle().Which.Contains.Should().Be("noodle bar, River Cafe, corner grocer");
        var moneyIn = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, ToFood("corner grocer", RecordDirection.In), token), token);

        moneyIn.Id.Should().NotBe(food.Id);

        // A phrase that is said to lead elsewhere leaves the rule that had it.
        var bills = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, ToBills("Corner Grocer"), token), token);

        bills.Id.Should().NotBe(food.Id);
        (await RulesAsync()).Should().BeEquivalentTo([("noodle bar, River Cafe", RecordDirection.Out, "Food"), ("corner grocer", RecordDirection.In, "Food"), ("Corner Grocer", RecordDirection.Out, "Bills")]);

        // A rule that is left with no phrase is deleted where another leads there already.
        (await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, ToBills("river cafe, noodle bar, a made-up baker"), token), token)).Id.Should().Be(bills.Id);
        (await RulesAsync()).Should().BeEquivalentTo([("corner grocer", RecordDirection.In, "Food"), ("Corner Grocer, river cafe, noodle bar, a made-up baker", RecordDirection.Out, "Bills")]);

        // A rule with no room left for the words gets a second rule beside it.
        var full = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = new string('g', RecordRule.ContainsMaxLength - 10), Direction = RecordDirection.Out, Explanation = RecordExplanation.Transfer }, token), token);
        var beside = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "a made-up network", Direction = RecordDirection.Out, Explanation = RecordExplanation.Transfer }, token), token);

        beside.Id.Should().NotBe(full.Id);
        beside.Contains.Should().Be("a made-up network");
        (await RulesAsync()).Should().HaveCount(4);

        async Task<List<(string Contains, RecordDirection Direction, string? Plot)>> RulesAsync() =>
            [.. (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Rules.Select(rule => (rule.Contains, rule.Direction, rule.Plot?.Name))];
    }

    [Fact]
    public async Task TwoRulesThatFindOneRecordByPhrasesAsLong_AreSaidToTie()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (viewerServices, viewer) = await database.CreateServicesForNewUserAsync(token);
        await using var viewerDisposal = viewerServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var home = await NewHouseholdAsync(owner.Id, token, (viewer.Id, PoolRole.Viewer));
        var ruleService = ownerServices.GetRequiredService<RecordRuleService>();
        await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "NEST FOOD HALL", -4m, RecordExplanation.None, token);
        await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 13), "NEST FOOD HALL", -5m, RecordExplanation.Transfer, token);
        var grocer = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 14), "CORNER GROCER", -4.34m, RecordExplanation.None, token);

        await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "food, grocer", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = home.FoodId }, token);

        (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Ties.Should().BeEmpty();
        (await ruleService.GetTieCountAsync(home.PoolId, token)).Should().Be(0);

        await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "river cafe, nest", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = home.BillsId }, token);

        var list = await ruleService.GetPoolRulesAsync(home.PoolId, token);
        var tie = list.Ties.Should().ContainSingle().Subject;

        // The tie names its two rules by their ids, and the rules of the same answer say where each leads.
        tie.Should().BeEquivalentTo(new { TakingPhrase = "food", OtherPhrase = "nest", Description = "NEST FOOD HALL", Records = 2 });
        list.Rules.Single(rule => rule.Id == tie.TakingId).Plot!.Name.Should().Be("Food");
        list.Rules.Single(rule => rule.Id == tie.OtherId).Plot!.Name.Should().Be("Bills");
        (await ruleService.GetTieCountAsync(home.PoolId, token)).Should().Be(1, "the tab's badge counts what the list says");
        (await SharesAsync(grocer, token)).Should().Be((RecordExplanation.Plots, home.FoodId));

        var viewerRules = viewerServices.GetRequiredService<RecordRuleService>();
        var strangerRules = strangerServices.GetRequiredService<RecordRuleService>();

        (await viewerRules.GetPoolRulesAsync(home.PoolId, token)).Ties.Should().ContainSingle();
        (await viewerRules.GetTieCountAsync(home.PoolId, token)).Should().Be(1);
        (await strangerRules.GetPoolRulesAsync(home.PoolId, token)).Should().BeEquivalentTo(RecordRuleList.Empty);
        (await strangerRules.GetTieCountAsync(home.PoolId, token)).Should().Be(0);
    }

    [Fact]
    public async Task ARule_SaysHowManyRecordsItFinds_ThatAreExplainedAsItSays()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (viewerServices, viewer) = await database.CreateServicesForNewUserAsync(token);
        await using var viewerDisposal = viewerServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var home = await NewHouseholdAsync(owner.Id, token, (viewer.Id, PoolRole.Viewer));
        var ruleService = ownerServices.GetRequiredService<RecordRuleService>();
        await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER 0412", -4.34m, RecordExplanation.None, token);
        await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 19), "CORNER GROCER 0519", -6m, RecordExplanation.None, token);
        await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 20), "CORNER GROCER 0601", -7m, RecordExplanation.Transfer, token);
        await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 22), "A MADE-UP NETWORK LTD", -32m, RecordExplanation.None, token);
        await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 23), "RIVER CAFE", -3m, RecordExplanation.None, token);

        (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Should().BeEquivalentTo(RecordRuleList.Empty);

        var toFood = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "corner grocer", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = home.FoodId }, token), token);
        var toInternet = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "made-up network", Direction = RecordDirection.Out, Explanation = RecordExplanation.Line, PlannedLineId = home.InternetId }, token), token);
        var toSavings = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "made-up savings", Explanation = RecordExplanation.Transfer }, token), token);

        // The grocer's record that was said to be a transfer by hand is found and is not as the rule says.
        var counts = await CountsAsync(ruleService);

        counts.Should().BeEquivalentTo(new Dictionary<int, int> { [toFood.Id] = 2, [toInternet.Id] = 1, [toSavings.Id] = 0 });
        (await CountsAsync(viewerServices.GetRequiredService<RecordRuleService>())).Should().BeEquivalentTo(counts);
        (await CountsAsync(strangerServices.GetRequiredService<RecordRuleService>())).Should().BeEmpty();

        async Task<Dictionary<int, int>> CountsAsync(RecordRuleService rules) =>
            (await rules.GetPoolRulesAsync(home.PoolId, token)).Rules.ToDictionary(rule => rule.Id, rule => rule.Records);
    }

    [Fact]
    public async Task AStatement_IsExplainedAsItIsRead_ByTheRuleWithTheMostWords()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, token);
        var ruleService = services.GetRequiredService<RecordRuleService>();
        var typed = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 14), "Spare change", -0.66m, RecordExplanation.None, token);

        await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "grocer", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = home.FoodId }, token);
        await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "corner grocer", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = home.BillsId }, token);
        await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "ROUND UP", Explanation = RecordExplanation.Transfer }, token);
        await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "insurer", Direction = RecordDirection.In, Explanation = RecordExplanation.Plots, PlotId = home.BillsId }, token);

        (await SharesAsync(typed, token)).Should().Be((RecordExplanation.None, null), "what was typed has other words than the bank's");

        (await services.GetRequiredService<StatementImportService>().ReadInAsync(home.BankAccountId, _statement, token)).Result.IsStored.Should().BeTrue();

        var records = await services.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(home.PoolId, new RecordFilter { Month = _january }, token);

        records.Select(record => (record.Description, record.Explanation, record.Shares.SingleOrDefault()?.Plot.Name)).Should().BeEquivalentTo(
        [
            ("ROUND UP 0001", RecordExplanation.Transfer, null),
            ("CORNER GROCER", RecordExplanation.Plots, "Bills"),
            ("A MADE-UP INSURER, REFUND", RecordExplanation.Plots, "Bills"),
            ("THE OTHER GROCER", RecordExplanation.Plots, (string?)"Food")
        ]);
        records.Single(record => record.Description == "ROUND UP 0001").Id.Should().Be(typed, "the typed record took its row, and the rule found the bank's words");
    }

    [Fact]
    public async Task ARuleThatLeadsNowhere_IsAMistakeOfTheCode_WordsThatAreNoneAreRefused_AndOneThatLeadsOutOfReach_IsNotMade()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (otherServices, other) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherServices;
        var home = await NewHouseholdAsync(user.Id, token);
        var elsewhere = await NewHouseholdAsync(user.Id, token);
        var notMine = await NewHouseholdAsync(other.Id, token);
        var ruleService = services.GetRequiredService<RecordRuleService>();

        // What no dialog sends: a rule that leads nowhere, or to two places.
        RecordRuleInput[] mistaken =
        [
            new() { Contains = "grocer", Explanation = RecordExplanation.None },
            new() { Contains = "grocer", Explanation = RecordExplanation.Line },
            new() { Contains = "grocer", Explanation = RecordExplanation.Plots },
            new() { Contains = "grocer", Explanation = RecordExplanation.Transfer, PlotId = home.FoodId },
            new() { Contains = "grocer", Explanation = RecordExplanation.Line, PlannedLineId = home.InternetId, PlotId = home.FoodId }
        ];

        foreach (var input in mistaken)
        {
            var create = () => ruleService.CreateAsync(home.PoolId, input, token);

            await create.Should().ThrowAsync<ArgumentException>();
        }

        // What a user can type: no words, or too many.
        foreach (var words in new[] { "   ", " , ,", new string('g', RecordRule.ContainsMaxLength + 1) })
        {
            (await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = words, Explanation = RecordExplanation.Transfer }, token)).Refusal.Should().Match("*words to look for*");
        }

        (await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "grocer", Explanation = RecordExplanation.Line, PlannedLineId = elsewhere.InternetId }, token)).Should().Be(ChangeResult.Gone, "a rule leads to a line of its own pool");
        (await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "grocer", Explanation = RecordExplanation.Plots, PlotId = notMine.FoodId }, token)).Should().Be(ChangeResult.Gone);
        (await ruleService.CreateAsync(notMine.PoolId, new RecordRuleInput { Contains = "grocer", Explanation = RecordExplanation.Transfer }, token)).Should().Be(ChangeResult.Gone);
        (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Rules.Should().BeEmpty();
        (await ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "grocer", Explanation = RecordExplanation.Plots, PlotId = elsewhere.FoodId }, token)).IsStored.Should().BeTrue("a plot of another pool of the user's is within reach");
        (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Rules.Should().ContainSingle().Which.Should().BeEquivalentTo(new { IsElsewhere = false, Plot = new { Id = elsewhere.FoodId, PoolId = elsewhere.PoolId, Name = "Food" } });
    }

    [Fact]
    public async Task ARule_IsMadeAndDeletedByThePoolsEditors_AndDeletingItLeavesItsRecords()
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
        var shop = await NewRecordAsync(shared.BankAccountId, new DateOnly(2027, 1, 12), "CORNER GROCER", -4.34m, RecordExplanation.None, token);
        var input = new RecordRuleInput { Contains = "grocer", Explanation = RecordExplanation.Transfer };

        (await viewerServices.GetRequiredService<RecordRuleService>().CreateAsync(shared.PoolId, input, token)).Should().Be(ChangeResult.Gone);
        (await strangerServices.GetRequiredService<RecordRuleService>().CreateAsync(shared.PoolId, input, token)).Should().Be(ChangeResult.Gone);
        (await SharesAsync(shop, token)).Should().Be((RecordExplanation.None, null));

        var rule = await database.MadeRuleAsync(editorServices.GetRequiredService<RecordRuleService>().CreateAsync(shared.PoolId, input, token), token);

        (await SharesAsync(shop, token)).Should().Be((RecordExplanation.Transfer, null));
        (await viewerServices.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(shared.PoolId, token)).Rules.Should().ContainSingle();
        (await strangerServices.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(shared.PoolId, token)).Rules.Should().BeEmpty();

        (await viewerServices.GetRequiredService<RecordRuleService>().DeleteAsync(rule.Id, token)).Should().Be(ChangeResult.Gone);
        (await strangerServices.GetRequiredService<RecordRuleService>().DeleteAsync(rule.Id, token)).Should().Be(ChangeResult.Gone);
        (await ownerServices.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(shared.PoolId, token)).Rules.Should().ContainSingle();

        (await ownerServices.GetRequiredService<RecordRuleService>().DeleteAsync(rule.Id, token)).Should().Be(ChangeResult.Stored);
        (await ownerServices.GetRequiredService<RecordRuleService>().DeleteAsync(rule.Id, token)).Should().Be(ChangeResult.Gone, "it is deleted once");

        (await ownerServices.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(shared.PoolId, token)).Rules.Should().BeEmpty();
        (await SharesAsync(shop, token)).Should().Be((RecordExplanation.Transfer, null), "what a rule explained stays explained");
    }

    [Fact]
    public async Task ARulesWords_AreChanged_AndTheRuleThenTakesWhatNobodyExplained()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (viewerServices, viewer) = await database.CreateServicesForNewUserAsync(token);
        await using var viewerDisposal = viewerServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var home = await NewHouseholdAsync(owner.Id, token, (viewer.Id, PoolRole.Viewer));
        var ruleService = ownerServices.GetRequiredService<RecordRuleService>();
        var newer = await NewRecordAsync(home.BankAccountId, new DateOnly(2027, 1, 5), "A MADE-UP INSURER - STANDING ORDER - VS 0001", -45m, RecordExplanation.None, token);
        var older = await NewRecordAsync(home.BankAccountId, new DateOnly(2026, 12, 5), "A Made-Up Insurér - VS 0001", -45m, RecordExplanation.None, token);
        var byHand = await NewRecordAsync(home.BankAccountId, new DateOnly(2026, 11, 5), "A MADE-UP INSURER - VS 0001", -45m, RecordExplanation.Transfer, token);

        var rule = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "A MADE-UP INSURER - STANDING ORDER - VS 0001", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = home.FoodId }, token), token);
        var cafe = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "river cafe", Direction = RecordDirection.Out, Explanation = RecordExplanation.Transfer }, token), token);
        var refund = await database.MadeRuleAsync(ruleService.CreateAsync(home.PoolId, new RecordRuleInput { Contains = "refund", Direction = RecordDirection.In, Explanation = RecordExplanation.Transfer }, token), token);

        (await SharesAsync(newer, token)).Should().Be((RecordExplanation.Plots, home.FoodId));
        (await SharesAsync(older, token)).Should().Be((RecordExplanation.None, null), "the rule's words are those of the newer statement");

        var changes = 0;
        ownerServices.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Records) ? 1 : 0;

        (await viewerServices.GetRequiredService<RecordRuleService>().SetTextAsync(rule.Id, "insurer", token)).Should().Be(ChangeResult.Gone);
        (await strangerServices.GetRequiredService<RecordRuleService>().SetTextAsync(rule.Id, "insurer", token)).Should().Be(ChangeResult.Gone);
        (await ruleService.SetTextAsync(int.MaxValue, "insurer", token)).Should().Be(ChangeResult.Gone);

        (await SharesAsync(older, token)).Should().Be((RecordExplanation.None, null));
        changes.Should().Be(0);

        (await ruleService.SetTextAsync(rule.Id, "  made-up insurer ", token)).Should().Be(ChangeResult.Stored);

        (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Rules.Select(found => found.Contains).Should().Equal("made-up insurer", "refund", "river cafe");
        (await SharesAsync(older, token)).Should().Be((RecordExplanation.Plots, home.FoodId), "neither case nor accents matter to a rule");
        (await SharesAsync(newer, token)).Should().Be((RecordExplanation.Plots, home.FoodId));
        (await SharesAsync(byHand, token)).Should().Be((RecordExplanation.Transfer, null), "a rule never changes a record that is explained");
        changes.Should().Be(1);

        (await ruleService.SetTextAsync(rule.Id, "made-up insurer", token)).Should().Be(ChangeResult.Unchanged);
        changes.Should().Be(1, "the same words change nothing");

        foreach (var words in new[] { "   ", " , ,", new string('g', RecordRule.ContainsMaxLength + 1) })
        {
            (await ruleService.SetTextAsync(rule.Id, words, token)).Refusal.Should().Match("*words to look for*");
        }

        (await ruleService.SetTextAsync(rule.Id, "RIVER CAFE", token)).Outcome.Should().Be(ChangeOutcome.Refused);
        (await ruleService.SetTextAsync(rule.Id, "a made-up baker, River  Cafe", token)).Refusal.Should().Contain("\"River Cafe\"", "the refusal names the phrase another rule has");
        changes.Should().Be(1, "what was refused tells nobody");

        // Several phrases go in with commas between them, each once.
        await ruleService.SetTextAsync(rule.Id, " made-up insurer ,, a made-up baker, MADE-UP  INSURER ", token);

        (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Rules.Single(found => found.Id == rule.Id).Contains.Should().Be("made-up insurer, a made-up baker");
        changes.Should().Be(2);

        // The same words for the other direction are another rule's to have.
        await ruleService.SetTextAsync(refund.Id, "Made-Up Insurer", token);

        (await ruleService.GetPoolRulesAsync(home.PoolId, token)).Rules.Select(found => (found.Contains, found.Direction)).Should().BeEquivalentTo([("made-up insurer, a made-up baker", RecordDirection.Out), ("Made-Up Insurer", RecordDirection.In), (cafe.Contains, RecordDirection.Out)]);
    }

    // A pool in pounds with two plots, a commitment for the internet out of Bills, and an account.
    private async Task<Household> NewHouseholdAsync(int ownerId, CancellationToken token, params (int UserId, PoolRole Role)[] members)
    {
        var food = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var bills = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var internet = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Internet", Amount = 32m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 22), IntervalMonths = 1, CreatedAt = _now };
        internet.Shares.Add(new PlannedLineShare { Plot = bills });
        var account = new BankAccount { Name = "Current", Currency = "GBP", StatedOn = new DateOnly(2026, 12, 31), CreatedAt = _now };
        var pool = new Pool { OwnerId = ownerId, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.AddRange([food, bills]);
        pool.Lines.Add(internet);
        pool.BankAccounts.Add(account);
        pool.Members.AddRange(members.Select(member => new PoolMember { UserId = member.UserId, Role = member.Role, AddedAt = _now }));

        await using var context = database.CreateContext();

        context.Add(pool);
        await context.SaveChangesAsync(token);

        return new Household(pool.Id, account.Id, food.Id, bills.Id, internet.Id);
    }

    private async Task<int> NewRecordAsync(int accountId, DateOnly date, string description, decimal amount, RecordExplanation explanation, CancellationToken token)
    {
        var record = new Record { BankAccountId = accountId, Date = date, Description = description, Amount = amount, Explanation = explanation, CreatedAt = _now };

        await using var context = database.CreateContext();

        context.Add(record);
        await context.SaveChangesAsync(token);

        return record.Id;
    }

    // What a record is, and the plot it is given to where it is given to one.
    private async Task<(RecordExplanation Explanation, int? PlotId)> SharesAsync(int recordId, CancellationToken token)
    {
        await using var context = database.CreateContext();

        var record = await context.Records.AsNoTracking().Include(record => record.Shares).SingleAsync(record => record.Id == recordId, token);

        return (record.Explanation, record.Shares.SingleOrDefault()?.PlotId);
    }

    private sealed record Household(int PoolId, int BankAccountId, int FoodId, int BillsId, int InternetId);
}