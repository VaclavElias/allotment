namespace Allotment.Tests.Services;

/// <summary>
/// How many commands each call behind a pool's Records tab sends to the database, as it is today, counted on
/// the made-up household as its owner. A change that adds a command to a call, or takes one away, changes its
/// number here and says so. How often the page makes each call is not seen here: that is counted from the log
/// of a running app. The tab bar alone counts the unexplained, and the rules come with their counts and their
/// ties in one call. The months ahead ask which pools they depend on, one question for each step away: the
/// pool counted here is tied to one other, which makes two, and a pool that is tied to none asks one.
/// </summary>
public class RecordsTabCommandsTests(HouseholdDatabase shared, DatabaseFixture database) : IClassFixture<HouseholdDatabase>, IClassFixture<DatabaseFixture>
{
    private Household Household => shared.Household;

    [Fact]
    public async Task WhatThePoolsPageAndItsTabBarRead()
    {
        var token = TestContext.Current.CancellationToken;
        var count = new CommandCount();
        await using var services = Household.SignIn(Household.Owner, count);
        var poolId = Household.Together.Id;
        var pools = services.GetRequiredService<PoolService>();
        var projections = services.GetRequiredService<ProjectionQueries>();

        List<string> sent =
        [
            await CountedAsync(count, "the pools of the sidebar", () => pools.GetPoolsAsync(token)),
            await CountedAsync(count, "the pool", () => pools.GetAsync(poolId, token)),
            await CountedAsync(count, "what deleting it would take", () => pools.GetDeletionCountsAsync(poolId, token)),
            await CountedAsync(count, "its months ahead", () => projections.GetPoolAsync(poolId, token: token)),
            await CountedAsync(count, "the summary currency", () => projections.GetSummaryCurrencyAsync(token)),
            await CountedAsync(count, "the unexplained, for the tab's badge", () => services.GetRequiredService<RecordQueries>().GetUnexplainedCountAsync(poolId, token)),
            await CountedAsync(count, "the rules that meet, for the tab's badge", () => services.GetRequiredService<RecordRuleService>().GetTieCountAsync(poolId, token))
        ];

        sent.Should().Equal(
            "the pools of the sidebar: 1",
            "the pool: 3",
            "what deleting it would take: 6",
            "its months ahead: 10",
            "the summary currency: 2",
            "the unexplained, for the tab's badge: 1",
            "the rules that meet, for the tab's badge: 2");
    }

    [Fact]
    public async Task WhatTheRecordsTabReads_OnTheWayIn_AndForAnotherFilter()
    {
        var token = TestContext.Current.CancellationToken;
        var count = new CommandCount();
        await using var services = Household.SignIn(Household.Owner, count);
        var poolId = Household.Together.Id;
        var records = services.GetRequiredService<RecordQueries>();
        var june = new Month(Household.Year, 6);

        List<string> sent =
        [
            await CountedAsync(count, "the accounts", () => services.GetRequiredService<BankAccountService>().GetPoolAccountsAsync(poolId, token)),
            await CountedAsync(count, "the lines offered", () => records.GetLineOffersAsync(poolId, token)),
            await CountedAsync(count, "the records that repeat", () => records.GetRepeatsAsync(poolId, token)),
            await CountedAsync(count, "the records of a month", () => records.GetPoolRecordsAsync(poolId, new RecordFilter { Month = june }, token)),
            await CountedAsync(count, "the unexplained records", () => records.GetPoolRecordsAsync(poolId, new RecordFilter { IsUnexplained = true }, token)),
            await CountedAsync(count, "the records of a search", () => records.GetPoolRecordsAsync(poolId, new RecordFilter { Search = "gym", Direction = RecordDirection.Out }, token)),
            await CountedAsync(count, "the records of a plot", () => records.GetPoolRecordsAsync(poolId, new RecordFilter { Search = "plot:house" }, token))
        ];

        // A list is the records with their parts in one command, and the plots the user sees in another
        // where a record of the list names a plot; a search by a plot or an account reads the names first.
        sent.Should().Equal(
            "the accounts: 1",
            "the lines offered: 2",
            "the records that repeat: 2",
            "the records of a month: 2",
            "the unexplained records: 1",
            "the records of a search: 1",
            "the records of a plot: 3");
    }

    [Fact]
    public async Task WhatTheRulesOfTheRecordsTabRead()
    {
        var token = TestContext.Current.CancellationToken;
        var count = new CommandCount();
        await using var services = Household.SignIn(Household.Owner, count);
        var poolId = Household.Together.Id;
        var rules = services.GetRequiredService<RecordRuleService>();

        List<string> sent =
        [
            await CountedAsync(count, "the rules, with their counts and their ties", () => rules.GetPoolRulesAsync(poolId, token)),
            await CountedAsync(count, "what the map says of records and rules", () => services.GetRequiredService<RecordQueries>().GetUsesAsync(poolId, token))
        ];

        // The rules, the records they are counted and tied over, and the plots they lead to that the user sees.
        sent.Should().Equal(
            "the rules, with their counts and their ties: 3",
            "what the map says of records and rules: 3");
    }

    [Fact]
    public async Task WhatASaveOnTheRecordsTabSends()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await Household.CreateAsync(database, token);
        var count = new CommandCount();
        await using var services = household.SignIn(household.Owner, count);
        var records = services.GetRequiredService<RecordService>();
        var explaining = services.GetRequiredService<ExplainingService>();
        var gym = household.Records.Where(record => record.Description == "GYM CLUB").Select(record => record.Id).ToList();
        var toHouse = ExplanationInput.Plots(new RecordShareInput(household.House.Id));
        var typed = new RecordInput { Date = new DateOnly(Household.Year, 6, 2), Description = "A made-up kiosk", Amount = -3m };
        var typedId = 0;

        // The gym's two records as "Plan this" saw them, given to House by then.
        var plan = new PlanInput
        {
            Kind = PlannedLineKind.Commitment,
            Line = new PlannedLineInput { Name = "Gym", Amount = 25m, Currency = "GBP", StartsOn = new DateOnly(Household.Year, 7, 3), IntervalMonths = 1, Shares = [new PlannedShareInput(household.House.Id)] },
            Records = [.. household.Records.Where(record => record.Description == "GYM CLUB").Select(record => new RepeatedRecord(record.Id, record.Date, record.Amount, RecordExplanation.Plots))],
            RuleText = "gym club"
        };

        List<string> sent =
        [
            await CountedAsync(count, "a note on two records", () => records.SetNotesAsync(gym, "made up", token)),
            await CountedAsync(count, "the same note again", () => records.SetNotesAsync(gym, "made up", token)),
            await CountedAsync(count, "two records given to a plot", () => explaining.ExplainAsync(gym, toHouse, token)),
            await CountedAsync(count, "the same plot again", () => explaining.ExplainAsync(gym, toHouse, token)),
            await CountedAsync(count, "a line made of two records, with its rule", () => explaining.PlanAsync(household.Together.Id, plan, token)),
            await CountedAsync(count, "a record typed", async () => typedId = TestChanges.MadeIdOf(await records.CreateAsync(household.Joint.Id, typed, token))),
            await CountedAsync(count, "a typed record changed", () => records.UpdateAsync(typedId, typed with { Amount = -4m }, token)),
            await CountedAsync(count, "a typed record deleted", () => records.DeleteAsync(typedId, token))
        ];

        // A change that had nothing to change reads and writes nothing. What is changed under the account's
        // lock, a typed record, finds its account first and then locks its row.
        sent.Should().Equal(
            "a note on two records: 2",
            "the same note again: 1",
            "two records given to a plot: 3",
            "the same plot again: 2",
            "a line made of two records, with its rule: 10",
            "a record typed: 2",
            "a typed record changed: 4",
            "a typed record deleted: 3");
    }

    // Does a piece of work and says how many commands it sent.
    private static async Task<string> CountedAsync(CommandCount count, string call, Func<Task> work)
    {
        count.Take();
        await work();

        return $"{call}: {count.Take()}";
    }
}