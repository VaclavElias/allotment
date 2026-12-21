namespace Allotment.Tests.Services;

/// <summary>
/// The demo is one user for the whole database, so these tests share it, in whatever order they run. A test
/// that depends on the demo's age starts by making the one it finds out of date.
/// </summary>
public class DemoServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private const string DemoProvider = "demo";

    private static readonly DateTimeOffset _start = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task TheDemo_IsOneUser_WithOneLogin()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = CreateServices(new Clock(_start));
        var demoService = services.GetRequiredService<DemoService>();

        await demoService.EnsureAsync(token);

        var user = await demoService.GetUserAsync(token);
        user.Should().NotBeNull();
        user.DisplayName.Should().Be("Demo visitor");
        (await CountAsync("SELECT COUNT(*) FROM dbo.UserLogins WHERE Provider = 'demo'")).Should().Be(1);
    }

    [Fact]
    public async Task ASecondStart_BuildsNothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = CreateServices(new Clock(_start));
        var demoService = services.GetRequiredService<DemoService>();
        await demoService.EnsureAsync(token);
        var first = await demoService.GetUserAsync(token);

        var wasBuilt = await demoService.EnsureAsync(token);

        wasBuilt.Should().BeFalse();
        (await demoService.GetUserAsync(token))!.Id.Should().Be(first!.Id);
        (await CountAsync("SELECT COUNT(*) FROM dbo.UserLogins WHERE Provider = 'demo'")).Should().Be(1);
    }

    [Fact]
    public async Task ADemoOfAnotherVersion_IsReplaced()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = CreateServices(new Clock(_start));
        var demoService = services.GetRequiredService<DemoService>();
        await demoService.EnsureAsync(token);
        var old = await demoService.GetUserAsync(token);

        await MakeTheDemoOutOfDateAsync(token);

        (await demoService.GetUserAsync(token)).Should().BeNull("the demo of another version is not the one to sign in to");

        var wasBuilt = await demoService.EnsureAsync(token);

        wasBuilt.Should().BeTrue();
        var current = await demoService.GetUserAsync(token);
        current!.Id.Should().NotBe(old!.Id);
        (await CountAsync($"SELECT COUNT(*) FROM dbo.Users WHERE Id = {old.Id}")).Should().Be(0);
        (await CountAsync("SELECT COUNT(*) FROM dbo.UserLogins WHERE Provider = 'demo'")).Should().Be(1);
    }

    [Fact]
    public async Task ADemoThatIsTooOld_IsBuiltAgain_AndAYoungerOneIsKept()
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new Clock(_start);
        await using var services = CreateServices(clock);
        var demoService = services.GetRequiredService<DemoService>();

        await MakeTheDemoOutOfDateAsync(token);

        (await demoService.EnsureAsync(token)).Should().BeTrue();
        var built = await demoService.GetUserAsync(token);

        clock.Now = _start.AddDays(29);
        (await demoService.EnsureAsync(token)).Should().BeFalse();

        clock.Now = _start.AddDays(31);
        (await demoService.EnsureAsync(token)).Should().BeTrue();

        var rebuilt = await demoService.GetUserAsync(token);
        rebuilt!.Id.Should().NotBe(built!.Id);
        rebuilt.CreatedAt.Should().Be(clock.Now.UtcDateTime);
    }

    [Fact]
    public async Task ARebuild_LeavesARealUserAlone()
    {
        var token = TestContext.Current.CancellationToken;
        var (userServices, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = userServices;
        await userServices.GetRequiredService<UserSettingsService>().SetPrimaryColourAsync(Colour.Park, token);

        var clock = new Clock(_start);
        await using var services = CreateServices(clock);
        var demoService = services.GetRequiredService<DemoService>();
        await MakeTheDemoOutOfDateAsync(token);
        await demoService.EnsureAsync(token);
        clock.Now = clock.Now.AddDays(40);

        (await demoService.EnsureAsync(token)).Should().BeTrue();

        (await CountAsync($"SELECT COUNT(*) FROM dbo.Users WHERE Id = {user.Id}")).Should().Be(1);
        (await CountAsync($"SELECT COUNT(*) FROM dbo.UserLogins WHERE UserId = {user.Id}")).Should().Be(1);
        (await userServices.GetRequiredService<UserSettingsService>().GetAsync(token)).PrimaryColour.Should().Be(Colour.Park);
    }

    private ServiceProvider CreateServices(Clock clock) =>
        new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock).AddAllotmentServices(database.ConnectionString).BuildServiceProvider();

    private async Task<int> CountAsync(string sql) => await database.ScalarAsync<int>(sql);

    // A demo whose login has another key is of another version of the content, which the next start replaces.
    private async Task MakeTheDemoOutOfDateAsync(CancellationToken token)
    {
        await using var context = database.CreateContext();

        await context.Database.ExecuteSqlAsync($"UPDATE dbo.UserLogins SET ProviderKey = 'an older version' WHERE Provider = {DemoProvider}", token);
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}