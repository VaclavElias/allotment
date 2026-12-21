using System.Reflection;

namespace Allotment.Tests.Services;

/// <summary>
/// A read-only user, the demo's, can change nothing. Every public method of a service that is not a query has
/// a call here, and a method without one fails <see cref="EveryChangingMethod_HasACallHere"/>, so a new method
/// cannot forget the guard unnoticed.
/// </summary>
public class ReadOnlyUserTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly Type[] _services = [typeof(PoolService), typeof(PlotService), typeof(UserSettingsService), typeof(AccountService)];

    // One call per changing method, each of which changes something for an ordinary user.
    private static readonly Dictionary<string, Func<Seed, IServiceProvider, CancellationToken, Task>> _calls = new()
    {
        ["PoolService.CreateAsync(String, String, CancellationToken)"] = (_, services, token) => services.GetRequiredService<PoolService>().CreateAsync("New", "EUR", token),
        ["PoolService.RenameAsync(Int32, String, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PoolService>().RenameAsync(seed.PoolId, "Changed", token),
        ["PoolService.SetColourAsync(Int32, Nullable`1, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PoolService>().SetColourAsync(seed.PoolId, Colour.Sky, token),
        ["PoolService.SetOpeningAsync(Int32, Month, Decimal, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PoolService>().SetOpeningAsync(seed.PoolId, new Month(2027, 3), 400m, token),
        ["PoolService.DeleteAsync(Int32, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PoolService>().DeleteAsync(seed.PoolId, token),
        ["PlotService.CreateAsync(Int32, String, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().CreateAsync(seed.PoolId, "New", token),
        ["PlotService.RenameAsync(Int32, String, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().RenameAsync(seed.PlotId, "Changed", token),
        ["PlotService.SetColourAsync(Int32, Nullable`1, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().SetColourAsync(seed.PlotId, Colour.Ivy, token),
        ["PlotService.SetOpeningAsync(Int32, Month, Decimal, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().SetOpeningAsync(seed.PlotId, new Month(2027, 3), 75m, token),
        ["PlotService.SetTargetAsync(Int32, Nullable`1, Nullable`1, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().SetTargetAsync(seed.PlotId, 900m, new Month(2027, 9), token),
        ["PlotService.DeleteAsync(Int32, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().DeleteAsync(seed.PlotId, token),
        ["UserSettingsService.SetPrimaryColourAsync(Nullable`1, CancellationToken)"] = (_, services, token) => services.GetRequiredService<UserSettingsService>().SetPrimaryColourAsync(Colour.Park, token),
        ["UserSettingsService.SetDensityAsync(Density, CancellationToken)"] = (_, services, token) => services.GetRequiredService<UserSettingsService>().SetDensityAsync(Density.Compact, token),
        ["UserSettingsService.SetSeasonAsync(Season, Boolean, CancellationToken)"] = (_, services, token) => services.GetRequiredService<UserSettingsService>().SetSeasonAsync(Season.Spring, true, token),
        ["AccountService.DeleteDataAsync(CancellationToken)"] = (_, services, token) => services.GetRequiredService<AccountService>().DeleteDataAsync(token),
        ["AccountService.DeleteAccountAsync(CancellationToken)"] = (_, services, token) => services.GetRequiredService<AccountService>().DeleteAccountAsync(token)
    };

    public static TheoryData<string> Calls => [.. _calls.Keys];

    [Fact]
    public void EveryChangingMethod_HasACallHere()
    {
        var changingMethods = _services
            .SelectMany(service => service.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(method => !method.IsSpecialName && !method.Name.StartsWith("Get", StringComparison.Ordinal))
            .Select(method => $"{method.DeclaringType!.Name}.{method.Name}({string.Join(", ", method.GetParameters().Select(parameter => parameter.ParameterType.Name))})");

        changingMethods.Should().BeEquivalentTo(_calls.Keys, "a method that changes something needs a call in ReadOnlyUserTests, which proves a read-only user cannot use it");
    }

    [Theory]
    [MemberData(nameof(Calls))]
    public async Task ForAReadOnlyUser_TheCallChangesNothing(string call)
    {
        var token = TestContext.Current.CancellationToken;
        var seed = await SeedAsync(token);
        await using var services = database.CreateServicesFor(seed.User, isReadOnly: true);
        var before = await SnapshotAsync(seed.User.Id, token);
        var refusals = 0;
        services.GetRequiredService<CurrentUser>().ChangeRefused += () => refusals++;

        var act = () => _calls[call](seed, services, token);

        // A method that returns what it creates cannot quietly do nothing, so it throws; every other one returns.
        if (call.Contains(".CreateAsync(", StringComparison.Ordinal))
        {
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*read only*");
        }
        else
        {
            await act.Should().NotThrowAsync();
        }

        refusals.Should().Be(1);
        (await SnapshotAsync(seed.User.Id, token)).Should().Be(before);
    }

    // Without this a call that changes nothing for anybody would pass the test above and prove nothing.
    [Theory]
    [MemberData(nameof(Calls))]
    public async Task ForAnOrdinaryUser_TheSameCallChangesSomething(string call)
    {
        var token = TestContext.Current.CancellationToken;
        var seed = await SeedAsync(token);
        await using var services = database.CreateServicesFor(seed.User);
        var before = await SnapshotAsync(seed.User.Id, token);

        await _calls[call](seed, services, token);

        (await SnapshotAsync(seed.User.Id, token)).Should().NotBe(before);
    }

    [Fact]
    public async Task IsReadOnly_FollowsTheSignedInUser()
    {
        var token = TestContext.Current.CancellationToken;
        var (ordinary, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = ordinary;
        await using var readOnly = database.CreateServicesFor(user, isReadOnly: true);

        (await ordinary.GetRequiredService<CurrentUser>().IsReadOnlyAsync()).Should().BeFalse();
        (await readOnly.GetRequiredService<CurrentUser>().IsReadOnlyAsync()).Should().BeTrue();
        (await readOnly.GetRequiredService<CurrentUser>().GetIdAsync()).Should().Be(user.Id);
    }

    [Fact]
    public async Task AReadOnlyUser_StillReadsEverything()
    {
        var token = TestContext.Current.CancellationToken;
        var user = await NewUserAsync(token);

        await using (var services = database.CreateServicesFor(user))
        {
            await services.GetRequiredService<UserSettingsService>().SetPrimaryColourAsync(Colour.Heather, token);
        }

        await using var readOnly = database.CreateServicesFor(user, isReadOnly: true);

        (await readOnly.GetRequiredService<UserSettingsService>().GetAsync(token)).PrimaryColour.Should().Be(Colour.Heather);
    }

    private async Task<User> NewUserAsync(CancellationToken token)
    {
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await services.DisposeAsync();

        return user;
    }

    // A user with a pool and a plot in it, for the calls to change.
    private async Task<Seed> SeedAsync(CancellationToken token)
    {
        var user = await NewUserAsync(token);
        var now = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
        var january = new Month(2027, 1);

        var plot = new Plot { Name = "Rent", StartsOn = january, CreatedAt = now };
        var pool = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = january, CreatedAt = now };
        pool.Plots.Add(plot);

        await using var context = database.CreateContext();

        context.Add(pool);
        await context.SaveChangesAsync(token);

        return new Seed(user, pool.Id, plot.Id);
    }

    // Everything the user owns, as text: two snapshots are equal only when nothing of theirs differs.
    private async Task<string> SnapshotAsync(int userId, CancellationToken token)
    {
        await using var context = database.CreateContext();

        var user = await context.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == userId, token);

        if (user is null) return "no user";

        var pools = await context.Pools.AsNoTracking()
            .Where(pool => pool.OwnerId == userId)
            .Include(pool => pool.Plots)
            .OrderBy(pool => pool.Id)
            .ToListAsync(token);

        var lines = pools.SelectMany(pool => pool.Plots
            .OrderBy(plot => plot.Id)
            .Select(plot => $"plot {plot.Name} {plot.Colour} {plot.StartsOn} {plot.OpeningBalance} {plot.Target} {plot.TargetMonth}")
            .Prepend($"pool {pool.Name} {pool.Currency} {pool.Colour} {pool.StartsOn} {pool.OpeningRemainder}"));

        return string.Join('\n', lines.Prepend($"settings {user.Settings.PrimaryColour} {user.Settings.Density} {user.Settings.Season} {user.Settings.ReduceMotion}"));
    }

    private sealed record Seed(User User, int PoolId, int PlotId);
}