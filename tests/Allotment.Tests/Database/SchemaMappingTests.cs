using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace Allotment.Tests.Database;

/// <summary>
/// Proves that the hand-written scripts and the EF Core model describe the same database.
/// </summary>
public class SchemaMappingTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 5, 10, 30, 0, 123, DateTimeKind.Utc);

    [Fact]
    public async Task Scripts_RecordTheirVersion()
    {
        var version = await database.ScalarAsync<int>("SELECT MAX(Version) FROM dbo.SchemaVersions");

        version.Should().Be(5);
    }

    [Fact]
    public async Task TheDatabase_IsMadeAsTheHostedOneIs_SoAReadTakesNoLock()
    {
        var isOn = await database.ScalarAsync<bool>("SELECT is_read_committed_snapshot_on FROM sys.databases WHERE database_id = DB_ID()");

        isOn.Should().BeTrue("Azure SQL has READ_COMMITTED_SNAPSHOT on, and a test that makes changes meet has to meet the locks the hosted database takes");
    }

    [Fact]
    public async Task EveryEntity_IsWrittenAndReadBack()
    {
        var token = TestContext.Current.CancellationToken;
        int userId;

        await using (var context = database.CreateContext())
        {
            var user = new User { DisplayName = "mapping", Email = "mapping@example.com", AvatarUrl = "https://example.com/mapping.png", CreatedAt = _now };
            user.Settings.PrimaryColour = Colour.Park;
            user.Settings.Density = Density.Compact;
            user.Settings.SummaryCurrency = "GBP";
            user.Settings.Season = Season.Summer;
            user.Settings.ReduceMotion = true;
            user.Logins.Add(new UserLogin { Provider = "google", ProviderKey = Guid.NewGuid().ToString("N") });

            context.Add(user);
            await context.SaveChangesAsync(token);

            userId = user.Id;
        }

        await using (var context = database.CreateContext())
        {
            var user = await context.Users.Include(u => u.Logins).SingleAsync(u => u.Id == userId, token);

            user.DisplayName.Should().Be("mapping");
            user.Email.Should().Be("mapping@example.com");
            user.AvatarUrl.Should().Be("https://example.com/mapping.png");
            user.CreatedAt.Should().Be(_now);
            user.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
            user.Settings.PrimaryColour.Should().Be(Colour.Park);
            user.Settings.Density.Should().Be(Density.Compact);
            user.Settings.SummaryCurrency.Should().Be("GBP");
            user.Settings.Season.Should().Be(Season.Summer);
            user.Settings.ReduceMotion.Should().BeTrue();
            user.Logins.Should().ContainSingle(l => l.Provider == "google");
        }
    }

    [Fact]
    public async Task EveryEntityOfThePlan_IsWrittenAndReadBack()
    {
        var token = TestContext.Current.CancellationToken;
        var january = new Month(2027, 1);
        var hash = System.Security.Cryptography.SHA256.HashData(Guid.NewGuid().ToByteArray());
        int ownerId, memberId, poolId;

        await using (var context = database.CreateContext())
        {
            var owner = new User { DisplayName = "plan owner", Email = "plan-owner@example.com", CreatedAt = _now };
            var member = new User { DisplayName = "plan member", Email = "plan-member@example.com", CreatedAt = _now };

            var pool = new Pool { Owner = owner, Name = "The house", Currency = "EUR", Colour = Colour.Park, StartsOn = january, OpeningRemainder = 1234.5678m, Position = 2, CreatedAt = _now };
            pool.Members.Add(new PoolMember { User = member, Role = PoolRole.Editor, Position = 3, AddedAt = _now });

            var bills = new Plot { Name = "Bills", Colour = Colour.Sky, StartsOn = january, OpeningBalance = 250.25m, Position = 1, CreatedAt = _now };
            var upkeep = new Plot { Name = "Upkeep", StartsOn = new Month(2027, 3), Target = 8000m, TargetMonth = new Month(2029, 6), CreatedAt = _now };
            pool.Plots.AddRange([bills, upkeep]);

            var rent = new PlannedLine { Kind = PlannedLineKind.Income, Name = "Rent", Amount = 650m, Currency = "EUR", StartsOn = new DateOnly(2027, 1, 5), IntervalMonths = 1, CreatedAt = _now };
            var insurance = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Insurance", Amount = 310.5m, Currency = "GBP", StartsOn = new DateOnly(2027, 11, 30), IntervalMonths = 12, EndsOn = new DateOnly(2031, 11, 30), CreatedAt = _now };
            insurance.Shares.Add(new PlannedLineShare { Plot = bills, Parts = 2 });
            insurance.Shares.Add(new PlannedLineShare { Plot = upkeep, Parts = 0.5m });
            pool.Lines.AddRange([rent, insurance]);

            pool.Rules.Add(new AllotmentRule { Plot = bills, Kind = AllotmentRuleKind.Needs, FromMonth = january });
            pool.Rules.Add(new AllotmentRule { Plot = bills, Kind = AllotmentRuleKind.Fixed, Amount = 75m, Currency = "GBP", FromMonth = january, UntilMonth = new Month(2027, 6), Position = 1 });
            pool.Rules.Add(new AllotmentRule { Plot = upkeep, Kind = AllotmentRuleKind.Percentage, Percentage = 12.5m, FromMonth = january, Position = 2 });
            pool.Rules.Add(new AllotmentRule { Plot = upkeep, Kind = AllotmentRuleKind.Target, FromMonth = new Month(2027, 3), Position = 3 });

            context.Add(pool);
            context.Add(new PoolInvitation { Pool = pool, TokenHash = hash, Role = PoolRole.Viewer, CreatedAt = _now, ExpiresAt = _now.AddDays(7) });
            context.Add(new PlanningRate { User = owner, Currency = "GBP", Rate = 0.85312345m });
            context.Add(new ExchangeRate { Date = new DateOnly(1999, 1, 4), Currency = "GBP", Rate = 0.7111m });
            await context.SaveChangesAsync(token);

            (ownerId, memberId, poolId) = (owner.Id, member.Id, pool.Id);
        }

        await using (var context = database.CreateContext())
        {
            var pool = await context.Pools
                .Include(p => p.Members)
                .Include(p => p.Plots)
                .Include(p => p.Lines).ThenInclude(l => l.Shares)
                .Include(p => p.Rules)
                .AsSplitQuery()
                .SingleAsync(p => p.Id == poolId, token);

            pool.Should().BeEquivalentTo(new { OwnerId = ownerId, Name = "The house", Currency = "EUR", Colour = Colour.Park, StartsOn = january, OpeningRemainder = 1234.5678m, Position = 2, CreatedAt = _now });
            pool.Members.Should().ContainSingle().Which.Should().BeEquivalentTo(new { UserId = memberId, Role = PoolRole.Editor, Position = 3, AddedAt = _now });

            var bills = pool.Plots.Single(p => p.Name == "Bills");
            var upkeep = pool.Plots.Single(p => p.Name == "Upkeep");
            bills.Should().BeEquivalentTo(new { Colour = Colour.Sky, StartsOn = january, OpeningBalance = 250.25m, Target = (decimal?)null, TargetMonth = (Month?)null, Position = 1 });
            upkeep.Should().BeEquivalentTo(new { Colour = (Colour?)null, StartsOn = new Month(2027, 3), Target = 8000m, TargetMonth = new Month(2029, 6) });

            pool.Lines.Single(l => l.Name == "Rent").Should().BeEquivalentTo(
                new { Kind = PlannedLineKind.Income, Amount = 650m, Currency = "EUR", StartsOn = new DateOnly(2027, 1, 5), IntervalMonths = 1, EndsOn = (DateOnly?)null });

            var insurance = pool.Lines.Single(l => l.Name == "Insurance");
            insurance.Should().BeEquivalentTo(
                new { Kind = PlannedLineKind.Commitment, Amount = 310.5m, Currency = "GBP", StartsOn = new DateOnly(2027, 11, 30), IntervalMonths = 12, EndsOn = new DateOnly(2031, 11, 30) });
            insurance.Shares.Select(s => (s.PlotId, s.Parts)).Should().BeEquivalentTo([(bills.Id, 2m), (upkeep.Id, 0.5m)]);

            pool.Rules.OrderBy(r => r.Position).Select(r => (r.PlotId, r.Kind, r.Amount, r.Currency, r.Percentage, r.FromMonth, r.UntilMonth)).Should().Equal(
                (bills.Id, AllotmentRuleKind.Needs, null, null, null, january, null),
                (bills.Id, AllotmentRuleKind.Fixed, 75m, "GBP", null, january, new Month(2027, 6)),
                (upkeep.Id, AllotmentRuleKind.Percentage, null, null, 12.5m, january, null),
                (upkeep.Id, AllotmentRuleKind.Target, null, null, null, new Month(2027, 3), null));

            var invitation = await context.PoolInvitations.SingleAsync(i => i.PoolId == poolId, token);
            invitation.TokenHash.Should().Equal(hash);
            invitation.Should().BeEquivalentTo(new { Role = PoolRole.Viewer, CreatedAt = _now, ExpiresAt = _now.AddDays(7) });

            (await context.PlanningRates.SingleAsync(r => r.UserId == ownerId, token)).Should().BeEquivalentTo(new { Currency = "GBP", Rate = 0.85312345m });
            (await context.ExchangeRates.SingleAsync(r => r.Date == new DateOnly(1999, 1, 4) && r.Currency == "GBP", token)).Rate.Should().Be(0.7111m);
        }
    }

    [Fact]
    public async Task EveryEntityOfTheRecords_IsWrittenAndReadBack()
    {
        var token = TestContext.Current.CancellationToken;
        var january = new Month(2027, 1);
        var key = new StatementRow(new DateOnly(2027, 1, 12), "DD", "A MADE-UP INSURER", -310.5m, 1189.75m).Key;
        int ownerId, poolId;

        await using (var context = database.CreateContext())
        {
            var owner = new User { DisplayName = "records owner", Email = "records-owner@example.com", CreatedAt = _now };
            var pool = new Pool { Owner = owner, Name = "The flat", Currency = "GBP", StartsOn = january, CreatedAt = _now };

            var bills = new Plot { Name = "Bills", StartsOn = january, CreatedAt = _now };
            var upkeep = new Plot { Name = "Upkeep", StartsOn = january, CreatedAt = _now };
            pool.Plots.AddRange([bills, upkeep]);

            var insurance = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Insurance", Amount = 310.5m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 12), IntervalMonths = 12, CreatedAt = _now };
            insurance.Shares.Add(new PlannedLineShare { Plot = bills });
            pool.Lines.Add(insurance);

            var account = new BankAccount { Name = "Current", Currency = "GBP", NumberEnd = "5678", StatedBalance = 1500.25m, StatedOn = new DateOnly(2027, 1, 11), Position = 2, CreatedAt = _now };
            var import = new StatementImport { User = owner, Reader = "Lloyds Bank", RowsRead = 12, RowsNew = 9, FirstDate = new DateOnly(2027, 1, 2), LastDate = new DateOnly(2027, 1, 14), ImportedAt = _now };
            account.Imports.Add(import);

            var shared = new Record { Import = import, Date = new DateOnly(2027, 1, 13), Description = "CORNER GROCER", Amount = -41.2345m, Explanation = RecordExplanation.Plots, CreatedAt = _now };
            shared.Shares.Add(new RecordShare { Plot = bills, Parts = 2 });
            shared.Shares.Add(new RecordShare { Plot = upkeep, Parts = 0.5m });

            account.Records.AddRange([
                new Record { Import = import, Date = new DateOnly(2027, 1, 12), Description = "A MADE-UP INSURER", BankType = "DD", Amount = -310.5m, Balance = 1189.75m, Note = "The yearly one", RowKey = key, Explanation = RecordExplanation.Line, Line = insurance, CreatedAt = _now },
                shared,
                new Record { Date = new DateOnly(2027, 1, 14), Description = "Typed by hand", Amount = 250m, CreatedAt = _now }]);
            pool.BankAccounts.Add(account);

            pool.RecordRules.Add(new RecordRule { Contains = "INSURER", Direction = RecordDirection.Out, Explanation = RecordExplanation.Line, Line = insurance });
            pool.RecordRules.Add(new RecordRule { Contains = "GROCER", Explanation = RecordExplanation.Plots, Plot = bills, Position = 1 });
            pool.RecordRules.Add(new RecordRule { Contains = "SAVINGS", Direction = RecordDirection.In, Explanation = RecordExplanation.Transfer, Position = 2 });

            context.Add(pool);
            await context.SaveChangesAsync(token);

            (ownerId, poolId) = (owner.Id, pool.Id);
        }

        await using (var context = database.CreateContext())
        {
            var pool = await context.Pools
                .Include(p => p.Plots)
                .Include(p => p.Lines)
                .Include(p => p.BankAccounts).ThenInclude(a => a.Imports)
                .Include(p => p.BankAccounts).ThenInclude(a => a.Records).ThenInclude(r => r.Shares)
                .Include(p => p.RecordRules)
                .AsSplitQuery()
                .SingleAsync(p => p.Id == poolId, token);

            var bills = pool.Plots.Single(p => p.Name == "Bills");
            var upkeep = pool.Plots.Single(p => p.Name == "Upkeep");
            var insurance = pool.Lines.Single();

            var account = pool.BankAccounts.Should().ContainSingle().Subject;
            account.Should().BeEquivalentTo(new { Name = "Current", Currency = "GBP", NumberEnd = "5678", StatedBalance = 1500.25m, StatedOn = new DateOnly(2027, 1, 11), Position = 2, CreatedAt = _now });

            var import = account.Imports.Should().ContainSingle().Subject;
            import.Should().BeEquivalentTo(new { UserId = ownerId, Reader = "Lloyds Bank", RowsRead = 12, RowsNew = 9, FirstDate = new DateOnly(2027, 1, 2), LastDate = new DateOnly(2027, 1, 14), ImportedAt = _now });

            account.Records.Single(r => r.Description == "A MADE-UP INSURER").Should().BeEquivalentTo(
                new { ImportId = import.Id, Date = new DateOnly(2027, 1, 12), BankType = "DD", Amount = -310.5m, Balance = 1189.75m, Note = "The yearly one", RowKey = key, Explanation = RecordExplanation.Line, PlannedLineId = insurance.Id, CreatedAt = _now });

            var shared = account.Records.Single(r => r.Description == "CORNER GROCER");
            shared.Should().BeEquivalentTo(new { ImportId = import.Id, Amount = -41.2345m, Balance = (decimal?)null, RowKey = (string?)null, Explanation = RecordExplanation.Plots, PlannedLineId = (int?)null });
            shared.Shares.Select(s => (s.PlotId, s.Parts)).Should().BeEquivalentTo([(bills.Id, 2m), (upkeep.Id, 0.5m)]);

            account.Records.Single(r => r.Description == "Typed by hand").Should().BeEquivalentTo(
                new { ImportId = (int?)null, BankType = (string?)null, Amount = 250m, Note = (string?)null, Explanation = RecordExplanation.None });

            pool.RecordRules.OrderBy(r => r.Position).Select(r => (r.Contains, r.Direction, r.Explanation, r.PlannedLineId, r.PlotId)).Should().Equal(
                ("INSURER", RecordDirection.Out, RecordExplanation.Line, insurance.Id, null),
                ("GROCER", RecordDirection.Any, RecordExplanation.Plots, null, bills.Id),
                ("SAVINGS", RecordDirection.In, RecordExplanation.Transfer, null, null));
            RecordPattern.Of(pool.RecordRules.Single(r => r.Contains == "INSURER")).Matches("a made-up insurer", -310.5m).Should().BeTrue();
        }
    }

    [Theory]
    [InlineData(RecordExplanation.Line, false)]
    [InlineData(RecordExplanation.Income, true)]
    [InlineData(RecordExplanation.None, true)]
    public async Task ARecord_HasAPlannedLine_WhenItPaysOne_AndOnlyThen(RecordExplanation explanation, bool hasLine)
    {
        var token = TestContext.Current.CancellationToken;
        await using var context = database.CreateContext();

        var (pool, account) = PoolWithAnAccount("line or none");
        var line = new PlannedLine { Kind = PlannedLineKind.Income, Name = "Rent", Amount = 650m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 5), IntervalMonths = 1, CreatedAt = _now };
        pool.Lines.Add(line);
        account.Records.Add(new Record { Date = new DateOnly(2027, 1, 5), Description = "RENT", Amount = 650m, Explanation = explanation, Line = hasLine ? line : null, CreatedAt = _now });
        context.Add(pool);

        var save = () => context.SaveChangesAsync(token);

        (await save.Should().ThrowAsync<DbUpdateException>()).WithInnerException<SqlException>().WithMessage("*CK_Records_PlannedLineId*");
    }

    [Theory]
    [InlineData(RecordExplanation.Plots, false)]
    [InlineData(RecordExplanation.Line, true)]
    [InlineData(RecordExplanation.Transfer, true)]
    [InlineData(RecordExplanation.None, false)]
    public async Task ARecordRule_LeadsWhereItsExplanationSays_AndNeverToNothing(RecordExplanation explanation, bool hasPlot)
    {
        var token = TestContext.Current.CancellationToken;
        await using var context = database.CreateContext();

        var (pool, _) = PoolWithAnAccount("rule");
        var plot = new Plot { Name = "Bills", StartsOn = new Month(2027, 1), CreatedAt = _now };
        pool.Plots.Add(plot);
        pool.RecordRules.Add(new RecordRule { Contains = "GROCER", Explanation = explanation, Plot = hasPlot ? plot : null });
        context.Add(pool);

        var save = () => context.SaveChangesAsync(token);

        (await save.Should().ThrowAsync<DbUpdateException>()).WithInnerException<SqlException>().WithMessage("*CK_RecordRules_*");
    }

    [Fact]
    public async Task OfAnAccountsNumber_OnlyFourDigitsAreStored()
    {
        var token = TestContext.Current.CancellationToken;
        await using var context = database.CreateContext();

        var (pool, account) = PoolWithAnAccount("number");
        account.NumberEnd = "56a8";
        context.Add(pool);

        var save = () => context.SaveChangesAsync(token);

        (await save.Should().ThrowAsync<DbUpdateException>()).WithInnerException<SqlException>().WithMessage("*CK_BankAccounts_NumberEnd*");
    }

    [Fact]
    public async Task APlot_HasOneNeedsRuleAtMost()
    {
        var token = TestContext.Current.CancellationToken;
        var january = new Month(2027, 1);
        await using var context = database.CreateContext();

        var plot = new Plot { Name = "Bills", StartsOn = january, CreatedAt = _now };
        var pool = new Pool { Owner = new User { DisplayName = "needs", Email = "needs@example.com", CreatedAt = _now }, Name = "Personal", Currency = "GBP", StartsOn = january, CreatedAt = _now };
        pool.Plots.Add(plot);
        pool.Rules.Add(new AllotmentRule { Plot = plot, Kind = AllotmentRuleKind.Needs, FromMonth = january });
        pool.Rules.Add(new AllotmentRule { Plot = plot, Kind = AllotmentRuleKind.Needs, FromMonth = january });
        context.Add(pool);

        var save = () => context.SaveChangesAsync(token);

        await save.Should().ThrowAsync<DbUpdateException>();
    }

    private static (Pool Pool, BankAccount BankAccount) PoolWithAnAccount(string name)
    {
        var owner = new User { DisplayName = name, Email = "records@example.com", CreatedAt = _now };
        var pool = new Pool { Owner = owner, Name = "Personal", Currency = "GBP", StartsOn = new Month(2027, 1), CreatedAt = _now };
        var account = new BankAccount { Name = "Current", Currency = "GBP", CreatedAt = _now };
        pool.BankAccounts.Add(account);

        return (pool, account);
    }

    [Fact]
    public async Task ARowsVersion_IsWrittenByTheDatabase_AndMovesWithEveryChange_AndRefusesNoSave()
    {
        var token = TestContext.Current.CancellationToken;
        var (pool, account) = PoolWithAnAccount("versions");
        var plot = new Plot { Name = "Bills", StartsOn = new Month(2027, 1), CreatedAt = _now };
        var line = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Rent", Amount = 800m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 1), IntervalMonths = 1, CreatedAt = _now };
        var rule = new AllotmentRule { Plot = plot, Kind = AllotmentRuleKind.Fixed, Amount = 100m, Currency = "GBP", FromMonth = new Month(2027, 1) };
        var record = new Record { Date = new DateOnly(2027, 1, 12), Description = "Corner Grocer", Amount = -12m, CreatedAt = _now };
        var recordRule = new RecordRule { Contains = "grocer", Explanation = RecordExplanation.Transfer };
        line.Shares.Add(new PlannedLineShare { Plot = plot });
        pool.Plots.Add(plot);
        pool.Lines.Add(line);
        pool.Rules.Add(rule);
        pool.RecordRules.Add(recordRule);
        account.Records.Add(record);

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        // Each of the seven has a version the database wrote, which the save read back, and no two are the same.
        string[] written = [.. new[] { pool.Version, plot.Version, line.Version, rule.Version, account.Version, record.Version, recordRule.Version }.Select(Convert.ToHexString)];
        written.Should().OnlyContain(version => version.Length == 16).And.OnlyHaveUniqueItems();

        await using (var context = database.CreateContext())
        {
            var stored = await context.PlannedLines.SingleAsync(l => l.Id == line.Id, token);
            stored.Version.Should().Equal(line.Version);

            stored.Name = "The rent";
            await context.SaveChangesAsync(token);

            stored.Version.Should().NotEqual(line.Version, "a change moves the version, and the save reads the new one back");
        }

        // It is no concurrency token: a save of a row that was changed since it was read is stored all the same.
        await using (var first = database.CreateContext())
        await using (var second = database.CreateContext())
        {
            var noted = await first.Records.SingleAsync(r => r.Id == record.Id, token);
            var described = await second.Records.SingleAsync(r => r.Id == record.Id, token);

            noted.Note = "The first save";
            await first.SaveChangesAsync(token);
            described.Description = "The second save";
            await second.SaveChangesAsync(token);

            described.Version.Should().NotEqual(noted.Version);
        }

        await using (var context = database.CreateContext())
        {
            var stored = await context.Records.AsNoTracking().SingleAsync(r => r.Id == record.Id, token);

            stored.Should().Match<Record>(r => r.Note == "The first save" && r.Description == "The second save");
            stored.Version.Should().NotEqual(record.Version);
        }
    }

    [Fact]
    public async Task ADataProtectionKey_IsWrittenAndReadBack()
    {
        var token = TestContext.Current.CancellationToken;
        var name = $"key-{Guid.NewGuid():N}";

        await using (var context = database.CreateContext())
        {
            context.DataProtectionKeys.Add(new DataProtectionKey { FriendlyName = name, Xml = "<key />" });
            await context.SaveChangesAsync(token);
        }

        await using (var context = database.CreateContext())
        {
            var key = await context.DataProtectionKeys.SingleAsync(k => k.FriendlyName == name, token);

            key.Xml.Should().Be("<key />");
        }
    }

    [Fact]
    public async Task DeletingAUser_RemovesTheirLogins()
    {
        var token = TestContext.Current.CancellationToken;
        var key = Guid.NewGuid().ToString("N");
        int userId;

        await using (var context = database.CreateContext())
        {
            var user = new User { DisplayName = "delete", Email = "delete@example.com", CreatedAt = _now };
            user.Logins.Add(new UserLogin { Provider = "google", ProviderKey = key });

            context.Add(user);
            await context.SaveChangesAsync(token);

            userId = user.Id;
        }

        await using (var context = database.CreateContext())
        {
            await context.Users.Where(u => u.Id == userId).ExecuteDeleteAsync(token);

            (await context.UserLogins.AnyAsync(l => l.ProviderKey == key, token)).Should().BeFalse();
        }
    }
}