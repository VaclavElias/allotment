namespace Allotment.Tests.Services;

/// <summary>
/// How many commands each call behind a pool's Records tab sends to the database, as it is today, counted on
/// the made-up household as its owner. A change that adds a command to a call, or takes one away, changes its
/// number here and says so. How often the page makes each call is not seen here: that is counted from the log
/// of a running app. The tab bar alone counts the unexplained, and the rules come with their counts and their
/// ties in one call.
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
        var projections = services.GetRequiredService<ProjectionService>();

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
            "its months ahead: 7",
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
        var gym = household.Records.Where(record => record.Description == "GYM CLUB").Select(record => record.Id).ToList();

        List<string> sent =
        [
            await CountedAsync(count, "a note on two records", () => records.SetNotesAsync(gym, "made up", token)),
            await CountedAsync(count, "two records given to a plot", () => records.ExplainAsync(gym, ExplanationInput.Plots(new RecordShareInput(household.House.Id)), token))
        ];

        sent.Should().Equal(
            "a note on two records: 2",
            "two records given to a plot: 3");
    }

    // Does a piece of work and says how many commands it sent.
    private static async Task<string> CountedAsync(CommandCount count, string call, Func<Task> work)
    {
        count.Take();
        await work();

        return $"{call}: {count.Take()}";
    }
}