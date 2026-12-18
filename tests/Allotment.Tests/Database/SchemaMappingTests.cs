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

        version.Should().Be(1);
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
            user.Settings.Season.Should().Be(Season.Summer);
            user.Settings.ReduceMotion.Should().BeTrue();
            user.Logins.Should().ContainSingle(l => l.Provider == "google");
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