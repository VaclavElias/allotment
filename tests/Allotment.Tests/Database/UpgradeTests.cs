using Microsoft.Data.SqlClient;

namespace Allotment.Tests.Database;

/// <summary>
/// The scripts from 005 on, run against a database that holds data (<see cref="Version4Data"/>): nothing that was
/// there is lost, and the application of today reads and changes what came out. A new script is run by these
/// tests with no change to them.
/// <para>
/// A script that converts or takes away something is named in <c>_converted</c> and brings tests of its own here,
/// named after it (<c>Script005_...</c>). The model fits the newest version alone, so such a test looks at the
/// database with SQL: it starts from <c>await using var database = await Version4Data.CreateDatabaseAsync();</c>,
/// goes to the script before with <see cref="DatabaseFixture.UpgradeAsync"/>, adds as SQL the rows the file does
/// not hold, runs the script and says what became of them. A second test makes the script fail after its first
/// write, as a column of a name it adds does, and holds a <see cref="DatabaseSnapshot"/> from before against one
/// from after: a script applies completely or not at all. A script that comes with a check for the maintainer to
/// run first, in <c>sql/checks</c>, has a test that holds what the check lists against what the script changes.
/// </para>
/// </summary>
public class UpgradeTests(UpgradedDatabase upgraded) : IClassFixture<UpgradedDatabase>
{
    // What the later scripts converted on purpose, a table by its name and a column as Table.Column: each has a
    // test here that says what became of it. The table of the scripts grows with every one, and is counted instead.
    // Script 005 gave the bank's accounts and the two columns that lead to them another name, and put right the
    // records a fault left, in what they are said to be and in the line they pay.
    private static readonly string[] _converted = ["SchemaVersions", "Accounts", "StatementImports.AccountId", "Records.AccountId", "Records.Explanation", "Records.PlannedLineId"];

    [Fact]
    public async Task TheScripts_AreAllRecorded_AndLoseNothingThatWasThere()
    {
        var recorded = await upgraded.Database.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.SchemaVersions");
        var newest = await upgraded.Database.ScalarAsync<int>("SELECT MAX(Version) FROM dbo.SchemaVersions");

        recorded.Should().Be(DatabaseFixture.LatestVersion);
        newest.Should().Be(DatabaseFixture.LatestVersion);
        Lines(upgraded.After.DifferencesFrom(upgraded.Before, _converted)).Should().BeEmpty("a script keeps every row that was there");
    }

    [Fact]
    public async Task TheOwner_FindsEverythingAsItWas()
    {
        var token = TestContext.Current.CancellationToken;
        var ann = await Version4Data.UserAsync(upgraded.Database, Version4Data.AnnEmail, token);
        await using var services = upgraded.Database.CreateServicesFor(ann);
        var poolService = services.GetRequiredService<PoolService>();
        var lineService = services.GetRequiredService<PlannedLineService>();
        var ruleService = services.GetRequiredService<AllotmentRuleService>();

        // The pools are in her order, which is not the order they were made in.
        var pools = await poolService.GetPoolsAsync(token);
        pools.Select(pool => (pool.Name, pool.Currency, pool.Role)).Should().Equal(("Cottage", "EUR", PoolRole.Owner), ("Home", "GBP", PoolRole.Owner));

        var cottage = pools[0];
        var home = (await poolService.GetAsync(pools[1].Id, token))!;
        home.Should().Match<PoolSummary>(pool => pool.Colour == Colour.Leaf && pool.OpeningRemainder == 150m);
        home.StartsOn.Should().Be(new Month(2026, 1));
        home.Plots.Select(plot => (plot.Name, plot.OpeningBalance, plot.Target)).Should().Equal(("Bills", 200m, null), ("Food", 0m, null), ("Holiday", 40m, 1200m));
        home.Plots[2].TargetMonth.Should().Be(new Month(2027, 6));

        // The insurance goes out of a plot of each of her pools, two to one, and is listed for both.
        var lines = await lineService.GetPoolLinesAsync(home.Id, token);
        lines.Select(line => (line.Name, line.Kind, line.Amount.Amount, line.Schedule.IntervalMonths)).Should().BeEquivalentTo([("Salary", PlannedLineKind.Income, 2000m, 1), ("Rent", PlannedLineKind.Commitment, 800m, 1), ("Insurance", PlannedLineKind.Commitment, 240m, 12)]);
        var insurance = lines.Single(line => line.Name == "Insurance");
        insurance.Schedule.EndsOn.Should().Be(new DateOnly(2030, 4, 10));
        insurance.Parts.Select(part => (part.Plot.Name, part.Parts, part.Amount)).Should().BeEquivalentTo([("Bills", 2m, 160m), ("Upkeep", 1m, 80m)]);
        (await lineService.GetPoolLinesAsync(cottage.Id, token)).Select(line => line.Name).Should().BeEquivalentTo("Council", "Insurance");

        var rules = await ruleService.GetPoolRulesAsync(home.Id, token);
        rules.Select(rule => (rule.Formula!.Kind, rule.Plot!.Name)).Should().Equal((AllotmentRuleKind.Needs, "Bills"), (AllotmentRuleKind.Fixed, "Food"), (AllotmentRuleKind.Target, "Holiday"), (AllotmentRuleKind.Percentage, "Upkeep"));
        rules[1].Formula!.Amount.Should().Be(new Money(300m, "GBP"));
        rules[1].Formula!.Until.Should().Be(new Month(2027, 12));
        rules[3].Formula!.Percentage.Should().Be(12.5m);
        (await ruleService.GetPoolRulesAsync(cottage.Id, token)).Select(rule => (rule.Formula!.Kind, rule.TakesFrom(home.Id))).Should().Equal((AllotmentRuleKind.Percentage, true), (AllotmentRuleKind.Needs, false));

        // The accounts hold what they held: what was said for their day, and the records since.
        var accounts = await services.GetRequiredService<BankAccountService>().GetPoolAccountsAsync(home.Id, token);
        accounts.Select(account => account.Name).Should().Equal("Current", "Savings");
        accounts[0].Should().Match<BankAccountSummary>(account => account.NumberEnd == "1234" && account.StatedBalance == 512.3m && account.StatedOn == new DateOnly(2026, 12, 20) && account.Balance == 512.3m && account.Records == 12 && account.LastDate == new DateOnly(2026, 12, 14));
        accounts[1].Should().Match<BankAccountSummary>(account => account.NumberEnd == null && account.Balance == 3101.25m && account.Records == 2);

        (await services.GetRequiredService<StatementImportService>().GetAccountImportsAsync(accounts[0].Id, token))
            .Should().ContainSingle().Which.Should().Match<ImportSummary>(import => import.Reader == "Made-up bank" && import.RowsRead == 4 && import.RowsNew == 3 && import.Records == 3);

        // The records are as they were explained, the newest first. The five a fault left are as such a record
        // starts: money in is the pool's income, and money out is not explained.
        var records = await services.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(home.Id, new RecordFilter(), token);
        records.Select(record => (record.Description, record.Explanation)).Should().Equal(
            ("Fault: interest, not explained", RecordExplanation.Income),
            ("Fault: money out that is income", RecordExplanation.None),
            ("Fault: money out that is an income's", RecordExplanation.None),
            ("Fault: money in that pays a commitment", RecordExplanation.Income),
            ("Fault: money in, not explained", RecordExplanation.Income),
            ("Market stall", RecordExplanation.Plots),
            ("Grocer refund", RecordExplanation.Plots),
            ("From current", RecordExplanation.Transfer),
            ("To savings", RecordExplanation.Transfer),
            ("Sold the old bike", RecordExplanation.Income),
            ("Cash machine", RecordExplanation.None),
            ("CORNER GROCER", RecordExplanation.Plots),
            ("HILL LETTINGS", RecordExplanation.Line),
            ("ACME LTD SALARY", RecordExplanation.Line));
        Record(records, "Market stall").Shares.Select(share => (share.Plot.Name, share.Parts, share.Amount)).Should().BeEquivalentTo([("Food", 2m, -40m), ("Bills", 1m, -20m)]);
        Record(records, "HILL LETTINGS").Should().Match<RecordSummary>(record => record.Line!.Name == "Rent" && record.Note == "December" && record.IsFromStatement && record.BankAccountName == "Current");
        Record(records, "Fault: money in that pays a commitment").Should().Match<RecordSummary>(record => record.Line == null && record.Note == "Kept" && !record.IsFromStatement);

        var recordRules = await services.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(home.Id, token);
        recordRules.Rules.Select(rule => (rule.Contains, rule.Direction, rule.Explanation)).Should().Equal(("acme ltd", RecordDirection.In, RecordExplanation.Line), ("grocer", RecordDirection.Out, RecordExplanation.Plots), ("interest", RecordDirection.In, RecordExplanation.Income), ("savings", RecordDirection.Any, RecordExplanation.Transfer));
        recordRules.Rules[0].Line!.Name.Should().Be("Salary");
        recordRules.Rules[1].Plot!.Name.Should().Be("Food");

        (await services.GetRequiredService<UserSettingsService>().GetAsync(token))
            .Should().BeEquivalentTo(new { PrimaryColour = (Colour?)Colour.Leaf, Density = Density.Cosy, SummaryCurrency = "GBP", Season = Season.FirstSnow, ReduceMotion = true });
    }

    [Fact]
    public async Task AMember_FindsTheSharedPoolsAsTheyWere_InAnOrderOfTheirOwn()
    {
        var token = TestContext.Current.CancellationToken;
        var ben = await Version4Data.UserAsync(upgraded.Database, Version4Data.BenEmail, token);
        await using var services = upgraded.Database.CreateServicesFor(ben);
        var recordQueries = services.GetRequiredService<RecordQueries>();

        // His own order: the shared Home first, his Garden, and the shared Cottage last.
        var pools = await services.GetRequiredService<PoolService>().GetPoolsAsync(token);
        pools.Select(pool => (pool.Name, pool.Role, pool.CanEdit)).Should().Equal(("Home", PoolRole.Editor, true), ("Garden", PoolRole.Owner, true), ("Cottage", PoolRole.Viewer, false));

        var (home, garden, cottage) = (pools[0], pools[1], pools[2]);

        // He may change the plots of Home and of his own pool, and not the one of Cottage, which he only looks at.
        (await services.GetRequiredService<PlotService>().GetEditablePlotsAsync(token)).Select(plot => plot.Name).Should().BeEquivalentTo("Bills", "Food", "Holiday", "Seeds");

        // He sees both parts of the insurance, the one in Cottage too.
        var lines = services.GetRequiredService<PlannedLineService>();
        (await lines.GetPoolLinesAsync(home.Id, token)).Single(line => line.Name == "Insurance").Parts.Select(part => (part.Plot.Name, part.Amount)).Should().BeEquivalentTo([("Bills", 160m), ("Upkeep", 80m)]);
        (await lines.GetPoolLinesAsync(garden.Id, token)).Should().ContainSingle().Which.Should().Match<LineSummary>(line => line.Name == "Compost" && line.Schedule.IsOnce && line.Amount.Amount == 10m);

        (await recordQueries.GetPoolRecordsAsync(home.Id, new RecordFilter(), token)).Should().HaveCount(14);
        (await recordQueries.GetPoolRecordsAsync(cottage.Id, new RecordFilter(), token))
            .Should().ContainSingle().Which.Should().Match<RecordSummary>(record => record.Description == "VILLAGE HALL" && record.Line!.Name == "Council" && record.Amount == -60m && record.Currency == "EUR" && record.IsFromStatement);
        (await recordQueries.GetPoolRecordsAsync(garden.Id, new RecordFilter(), token))
            .Should().ContainSingle().Which.Should().Match<RecordSummary>(record => record.Description == "Seed shop" && record.Shares.Single().Plot.Name == "Seeds");

        // The account of Cottage holds what was said and the one record since, and its statement was read by a user who is gone.
        var euro = (await services.GetRequiredService<BankAccountService>().GetPoolAccountsAsync(cottage.Id, token)).Should().ContainSingle().Subject;
        euro.Should().Match<BankAccountSummary>(account => account.Name == "Euro account" && account.Currency == "EUR" && account.NumberEnd == "9876" && account.Balance == -100m);
        (await services.GetRequiredService<StatementImportService>().GetAccountImportsAsync(euro.Id, token)).Should().ContainSingle().Which.Records.Should().Be(1);

        (await services.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(garden.Id, token)).Rules
            .Should().ContainSingle().Which.Should().Match<RecordRuleSummary>(rule => rule.Contains == "seed" && rule.Direction == RecordDirection.Out && rule.Plot!.Name == "Seeds");

        // The empty object, which every user starts with, reads as a user who chose nothing.
        (await services.GetRequiredService<UserSettingsService>().GetAsync(token)).Should().BeEquivalentTo(new UserSettings());
    }

    [Fact]
    public async Task TheApplication_ChangesWhatTheScriptsLeft()
    {
        var token = TestContext.Current.CancellationToken;
        await using var database = await Version4Data.CreateDatabaseAsync();
        await database.UpgradeAsync();
        var ann = await Version4Data.UserAsync(database, Version4Data.AnnEmail, token);
        var ben = await Version4Data.UserAsync(database, Version4Data.BenEmail, token);
        await using var annServices = database.CreateServicesFor(ann);
        await using var benServices = database.CreateServicesFor(ben);
        var annPools = annServices.GetRequiredService<PoolService>();
        var annLines = annServices.GetRequiredService<PlannedLineService>();
        var annAccounts = annServices.GetRequiredService<BankAccountService>();
        var benRecords = benServices.GetRequiredService<RecordQueries>();
        var pools = await annPools.GetPoolsAsync(token);
        var (cottage, home) = (pools[0], (await annPools.GetAsync(pools[1].Id, token))!);
        var (bills, food) = (home.Plots[0], home.Plots[1]);
        var insurance = await InsuranceAsync(annLines, home.Id, token);
        var upkeepId = insurance.Parts.Single(part => part.PlotId != bills.Id).PlotId;
        var turned = Record(await benRecords.GetPoolRecordsAsync(home.Id, new RecordFilter(), token), "Fault: money out that is income");

        // The owner saves the insurance by the version the script gave it, its parts alone, and a save that
        // still holds that version is late.
        var asStored = new PlannedLineInput { Name = "Insurance", Amount = 240m, Currency = "GBP", StartsOn = new DateOnly(2026, 4, 10), IntervalMonths = 12, EndsOn = new DateOnly(2030, 4, 10), Shares = [new(bills.Id, 1), new(upkeepId, 1)] };
        (await annLines.UpdateAsync(insurance.Id, asStored, insurance.Version, token)).Should().Be(ChangeResult.Stored);
        (await annLines.UpdateAsync(insurance.Id, asStored with { Amount = 250m }, insurance.Version, token)).Should().Be(ChangeResult.ChangedMeanwhile);
        var saved = await InsuranceAsync(annLines, home.Id, token);

        // An editor notes the record the script made "not explained" and says which plot it came out of. The
        // owner adds an account, and deletes Cottage, which takes the insurance's part there with it.
        var noted = await benServices.GetRequiredService<RecordService>().SetNotesAsync([turned.Id], "Was typed as coming in", token);
        var explained = await benServices.GetRequiredService<ExplainingService>().ExplainAsync([turned.Id], ExplanationInput.Plots(new RecordShareInput(food.Id)), token);
        var added = await annAccounts.CreateAsync(home.Id, new BankAccountInput { Name = "Joint", Currency = "GBP", Balance = 10m }, token);
        await annPools.DeleteAsync(cottage.Id, token);
        var left = await InsuranceAsync(annLines, home.Id, token);

        saved.Version.Should().NotEqual(insurance.Version);
        saved.Parts.Select(part => part.Amount).Should().Equal(120m, 120m);
        noted.Outcome.Should().Be(ChangeOutcome.Stored);
        explained.Outcome.Should().Be(ChangeOutcome.Stored);
        added.Should().NotBeNull();
        left.Version.Should().NotEqual(saved.Version);
        left.Parts.Should().ContainSingle().Which.Should().Match<PlotPart>(part => part.PlotId == bills.Id && part.Amount == 240m);
        Record(await benRecords.GetPoolRecordsAsync(home.Id, new RecordFilter(), token), "Fault: money out that is income")
            .Should().Match<RecordSummary>(record => record.Explanation == RecordExplanation.Plots && record.Note == "Was typed as coming in" && record.Shares.Single().Plot.Name == "Food");
        (await annAccounts.GetPoolAccountsAsync(home.Id, token)).Select(account => account.Name).Should().Equal("Current", "Savings", "Joint");
        (await annServices.GetRequiredService<AllotmentRuleService>().GetPoolRulesAsync(home.Id, token)).Select(rule => rule.Plot!.Name).Should().Equal("Bills", "Food", "Holiday");
        (await annPools.GetPoolsAsync(token)).Select(pool => pool.Name).Should().Equal("Home");
        (await benServices.GetRequiredService<PoolService>().GetPoolsAsync(token)).Select(pool => pool.Name).Should().Equal("Home", "Garden");
    }

    [Fact]
    public async Task Script005_GivesTheBanksAccountsAnotherName_AndKeepsWhatTheyHeld()
    {
        await using var database = await Version4Data.CreateDatabaseAsync();
        var accounts = await database.ScalarAsync<string>(AccountsSql("Accounts"));
        var imports = await database.ScalarAsync<string>(LeadsSql("StatementImports", "AccountId"));
        var records = await database.ScalarAsync<string>(LeadsSql("Records", "AccountId"));

        await database.UpgradeAsync(5);

        accounts.Should().Contain("Current").And.Contain("Savings").And.Contain("Euro account").And.Contain("Garden money");
        (await database.ScalarAsync<string>(AccountsSql("BankAccounts"))).Should().Be(accounts);
        (await database.ScalarAsync<string>(LeadsSql("StatementImports", "BankAccountId"))).Should().Be(imports);
        (await database.ScalarAsync<string>(LeadsSql("Records", "BankAccountId"))).Should().Be(records);

        // Nothing keeps the old name: no table, key, default or check, no index and no column.
        (await database.ScalarAsync<string>("""
            SELECT ISNULL(STRING_AGG(named.name, N', '), N'')
            FROM (
                SELECT name FROM sys.objects WHERE is_ms_shipped = 0
                UNION ALL SELECT i.name FROM sys.indexes AS i JOIN sys.tables AS t ON t.object_id = i.object_id WHERE i.name IS NOT NULL
                UNION ALL SELECT c.name FROM sys.columns AS c JOIN sys.tables AS t ON t.object_id = c.object_id
            ) AS named
            WHERE named.name LIKE N'%Account%' AND named.name NOT LIKE N'%BankAccount%'
            """)).Should().BeEmpty();
    }

    [Fact]
    public async Task Script005_PutsRightTheRecordsAFaultLeft_WhichItsCheckListsBeforehand_AndNoOther()
    {
        var token = TestContext.Current.CancellationToken;
        await using var database = await Version4Data.CreateDatabaseAsync();
        var check = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "sql", "checks", "005-records-to-put-right.sql"), token);
        var before = await RecordsAsync(database, token);
        var listed = await ReadAsync(database, check, row => (Id: row.GetInt32(row.GetOrdinal("Id")), Becomes: row.GetString(row.GetOrdinal("Becomes"))), token);

        await database.UpgradeAsync(5);

        var after = await RecordsAsync(database, token);
        var changed = after.Where(record => record.Value != before[record.Key]).ToList();

        // A record that paid a line of the wrong kind loses the line, and the note it had is kept (the snapshot says so).
        changed.Select(record => (record.Value.Description, record.Value.Explanation, record.Value.LineId)).Should().BeEquivalentTo(new (string, string, int?)[]
        {
            ("Fault: money in, not explained", "Income", null),
            ("Fault: money in that pays a commitment", "Income", null),
            ("Fault: money out that is an income's", "None", null),
            ("Fault: money out that is income", "None", null),
            ("Fault: interest, not explained", "Income", null)
        });
        after.Should().HaveCount(before.Count);
        listed.Should().BeEquivalentTo(changed.Select(record => (Id: record.Key, Becomes: record.Value.Explanation)), "the check lists what the script changes, and nothing else");

        // The check is for a database the script was not run against yet.
        var late = () => ReadAsync(database, check, row => row.GetInt32(0), token);

        (await late.Should().ThrowAsync<SqlException>()).WithMessage("*run it against a database at version 4*");
    }

    [Fact]
    public async Task Script005_ThatFails_LeavesNothingOfItself()
    {
        var token = TestContext.Current.CancellationToken;
        await using var database = await Version4Data.CreateDatabaseAsync();

        // A column of the name the script gives one of its own stands in the way of its last statement, which
        // it meets after it put the records right, renamed everything and gave six tables their version.
        await database.ExecuteAsync("ALTER TABLE dbo.RecordRules ADD Version int NULL;");
        var before = await DatabaseSnapshot.TakeAsync(database, token);
        var run = () => database.UpgradeAsync(5);

        await run.Should().ThrowAsync<SqlException>();

        database.Version.Should().Be(4);
        (await database.ScalarAsync<int>("SELECT MAX(Version) FROM dbo.SchemaVersions")).Should().Be(4);
        (await database.ScalarAsync<string>("SELECT ISNULL(STRING_AGG(t.name, N', '), N'') FROM sys.columns AS c JOIN sys.tables AS t ON t.object_id = c.object_id WHERE c.name = N'Version' AND t.name NOT IN (N'RecordRules', N'SchemaVersions')")).Should().BeEmpty("no table keeps a version");
        (await database.ScalarAsync<int>("SELECT COUNT(*) FROM sys.tables WHERE name IN (N'Accounts', N'BankAccounts')")).Should().Be(1);
        (await database.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.Accounts")).Should().Be(4);
        Lines((await DatabaseSnapshot.TakeAsync(database, token)).DifferencesFrom(before)).Should().BeEmpty("a script applies completely or not at all");
    }

    [Fact]
    public async Task AScript_RunASecondTime_Refuses_AndChangesNothing()
    {
        var token = TestContext.Current.CancellationToken;

        for (var version = 1; version <= DatabaseFixture.LatestVersion; version++)
        {
            var scriptVersion = version;
            var again = () => upgraded.Database.RunScriptAsync(scriptVersion);

            (await again.Should().ThrowAsync<SqlException>()).WithMessage($"Schema version {scriptVersion} is already applied*");
        }

        Lines((await DatabaseSnapshot.TakeAsync(upgraded.Database, token)).DifferencesFrom(upgraded.After)).Should().BeEmpty("a script that refuses changes nothing");
    }

    private static RecordSummary Record(IEnumerable<RecordSummary> records, string description) => records.Single(record => record.Description == description);

    private static async Task<LineSummary> InsuranceAsync(PlannedLineService lines, int poolId, CancellationToken token) =>
        (await lines.GetPoolLinesAsync(poolId, token)).Single(line => line.Name == "Insurance");

    // The bank's accounts as one text, by the name their table has at the time.
    private static string AccountsSql(string table) =>
        $"SELECT STRING_AGG(CONCAT_WS(N'|', Id, PoolId, Name, Currency, ISNULL(NumberEnd, N'-'), StatedBalance, StatedOn, Position, CreatedAt), N'; ') WITHIN GROUP (ORDER BY Id) FROM dbo.{table}";

    // Which account each row of a table leads to, by the name the column has at the time.
    private static string LeadsSql(string table, string column) =>
        $"SELECT STRING_AGG(CONCAT(Id, N'>', {column}), N', ') WITHIN GROUP (ORDER BY Id) FROM dbo.{table}";

    // What each record is said to be and the line it pays, by its id.
    private static async Task<Dictionary<int, (string Description, string Explanation, int? LineId)>> RecordsAsync(DatabaseFixture database, CancellationToken token)
    {
        var rows = await ReadAsync(
            database,
            "SELECT Id, Description, Explanation, PlannedLineId FROM dbo.Records",
            row => (Id: row.GetInt32(0), Description: row.GetString(1), Explanation: row.GetString(2), LineId: row.IsDBNull(3) ? (int?)null : row.GetInt32(3)),
            token);

        return rows.ToDictionary(row => row.Id, row => (row.Description, row.Explanation, row.LineId));
    }

    // The rows a query answers with, read as they are: the model fits the newest version alone.
    private static async Task<List<T>> ReadAsync<T>(DatabaseFixture database, string sql, Func<SqlDataReader, T> read, CancellationToken token)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(token);

        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(token);
        var rows = new List<T>();

        while (await reader.ReadAsync(token))
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    // As one text, so that a failure names every difference and not the first alone.
    private static string Lines(IReadOnlyList<string> differences) => string.Join(Environment.NewLine, differences);
}