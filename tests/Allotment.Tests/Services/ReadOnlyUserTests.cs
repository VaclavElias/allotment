using System.Reflection;

namespace Allotment.Tests.Services;

/// <summary>
/// A read-only user, the demo's, can change nothing. Every public method of a service that is not a query has
/// a call here, and a method without one fails <see cref="EveryChangingMethod_HasACallHere"/>, so a new method
/// cannot forget the guard unnoticed.
/// </summary>
public class ReadOnlyUserTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly Type[] _services = [typeof(UserSettingsService), typeof(AccountService)];

    // One call per changing method, each of which changes something for an ordinary user.
    private static readonly Dictionary<string, Func<IServiceProvider, CancellationToken, Task>> _calls = new()
    {
        ["UserSettingsService.SetPrimaryColourAsync(Nullable`1, CancellationToken)"] = (services, token) => services.GetRequiredService<UserSettingsService>().SetPrimaryColourAsync(Colour.Park, token),
        ["UserSettingsService.SetDensityAsync(Density, CancellationToken)"] = (services, token) => services.GetRequiredService<UserSettingsService>().SetDensityAsync(Density.Compact, token),
        ["UserSettingsService.SetSeasonAsync(Season, Boolean, CancellationToken)"] = (services, token) => services.GetRequiredService<UserSettingsService>().SetSeasonAsync(Season.Spring, true, token),
        ["AccountService.DeleteAccountAsync(CancellationToken)"] = (services, token) => services.GetRequiredService<AccountService>().DeleteAccountAsync(token)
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
        var user = await NewUserAsync(token);
        await using var services = database.CreateServicesFor(user, isReadOnly: true);
        var before = await SnapshotAsync(user.Id, token);
        var refusals = 0;
        services.GetRequiredService<CurrentUser>().ChangeRefused += () => refusals++;

        var act = () => _calls[call](services, token);

        await act.Should().NotThrowAsync();

        refusals.Should().Be(1);
        (await SnapshotAsync(user.Id, token)).Should().Be(before);
    }

    // Without this a call that changes nothing for anybody would pass the test above and prove nothing.
    [Theory]
    [MemberData(nameof(Calls))]
    public async Task ForAnOrdinaryUser_TheSameCallChangesSomething(string call)
    {
        var token = TestContext.Current.CancellationToken;
        var user = await NewUserAsync(token);
        await using var services = database.CreateServicesFor(user);
        var before = await SnapshotAsync(user.Id, token);

        await _calls[call](services, token);

        (await SnapshotAsync(user.Id, token)).Should().NotBe(before);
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

    // Everything the user owns, as text: two snapshots are equal only when nothing of theirs differs.
    private async Task<string> SnapshotAsync(int userId, CancellationToken token)
    {
        await using var context = database.CreateContext();

        var user = await context.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == userId, token);

        return user is null ? "no user" : $"settings {user.Settings.PrimaryColour} {user.Settings.Density} {user.Settings.Season} {user.Settings.ReduceMotion}";
    }
}