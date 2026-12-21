namespace Allotment.Tests.Services;

public class AccountServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task DeletingTheAccount_TakesTheUserAndTheirLogins_AndLeavesOtherUsers()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await using var friendDisposal = friendServices;
        await friendServices.GetRequiredService<UserSettingsService>().SetPrimaryColourAsync(Colour.Park, token);

        var isDeleted = await services.GetRequiredService<AccountService>().DeleteAccountAsync(token);

        isDeleted.Should().BeTrue();
        (await friendServices.GetRequiredService<UserService>().ExistsAsync(user.Id, token)).Should().BeFalse();
        (await friendServices.GetRequiredService<UserService>().ExistsAsync(friend.Id, token)).Should().BeTrue();
        (await friendServices.GetRequiredService<UserSettingsService>().GetAsync(token)).PrimaryColour.Should().Be(Colour.Park);

        await using var context = database.CreateContext();

        (await context.UserLogins.AnyAsync(login => login.UserId == user.Id, token)).Should().BeFalse();
        (await context.UserLogins.AnyAsync(login => login.UserId == friend.Id, token)).Should().BeTrue();
    }

    [Fact]
    public async Task AReadOnlyUser_KeepsTheAccount()
    {
        var token = TestContext.Current.CancellationToken;
        var (ordinary, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = ordinary;
        await using var readOnly = database.CreateServicesFor(user, isReadOnly: true);

        var isDeleted = await readOnly.GetRequiredService<AccountService>().DeleteAccountAsync(token);

        isDeleted.Should().BeFalse();
        (await ordinary.GetRequiredService<UserService>().ExistsAsync(user.Id, token)).Should().BeTrue();
    }
}