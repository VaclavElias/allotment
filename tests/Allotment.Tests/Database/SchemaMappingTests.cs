using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;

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

        version.Should().Be(2);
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