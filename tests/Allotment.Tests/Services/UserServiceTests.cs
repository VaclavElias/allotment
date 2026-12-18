namespace Allotment.Tests.Services;

public class UserServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task TheFirstSignIn_CreatesTheUserAndTheLogin()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = database.CreateServices();
        var login = NewLogin("Ada Lovelace");

        var user = await services.GetRequiredService<UserService>().SignInAsync(login, token);

        await using var context = database.CreateContext();
        var stored = await context.Users.Include(u => u.Logins).SingleAsync(u => u.Id == user.Id, token);

        stored.DisplayName.Should().Be("Ada Lovelace");
        stored.Email.Should().Be(login.Email);
        stored.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        stored.Logins.Should().ContainSingle(l => l.Provider == "google" && l.ProviderKey == login.ProviderKey);
    }

    [Fact]
    public async Task ALaterSignIn_ReturnsTheSameUser_AndRefreshesTheProfile()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = database.CreateServices();
        var userService = services.GetRequiredService<UserService>();
        var login = NewLogin("Grace Hopper");

        var first = await userService.SignInAsync(login, token);
        var second = await userService.SignInAsync(login with { DisplayName = "Rear Admiral Hopper", AvatarUrl = "https://example.com/grace.png" }, token);

        second.Id.Should().Be(first.Id);

        await using var context = database.CreateContext();
        var stored = await context.Users.Include(u => u.Logins).SingleAsync(u => u.Id == first.Id, token);

        stored.DisplayName.Should().Be("Rear Admiral Hopper");
        stored.AvatarUrl.Should().Be("https://example.com/grace.png");
        stored.Logins.Should().ContainSingle();
    }

    [Fact]
    public async Task TheSameEmailFromAnotherProvider_IsAnotherUser()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = database.CreateServices();
        var userService = services.GetRequiredService<UserService>();
        var login = NewLogin("Alan Turing");

        var fromGoogle = await userService.SignInAsync(login, token);
        var fromElsewhere = await userService.SignInAsync(login with { Provider = "elsewhere" }, token);

        fromElsewhere.Id.Should().NotBe(fromGoogle.Id);
    }

    [Fact]
    public async Task ExistsAsync_TellsAStoredUserFromAMissingOne()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = database.CreateServices();
        var userService = services.GetRequiredService<UserService>();
        var user = await userService.SignInAsync(NewLogin("Katherine Johnson"), token);

        (await userService.ExistsAsync(user.Id, token)).Should().BeTrue();
        (await userService.ExistsAsync(int.MaxValue, token)).Should().BeFalse();
    }

    private static ExternalLogin NewLogin(string name)
    {
        var key = Guid.NewGuid().ToString("N");

        return new ExternalLogin("google", key, name, $"{key}@example.com", null);
    }
}