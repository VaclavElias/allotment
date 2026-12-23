namespace Allotment.Tests.Services;

public class UserSettingsServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task ANewUser_HasNoColourOfTheirOwn()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var settingsService = services.GetRequiredService<UserSettingsService>();

        var settings = await settingsService.GetAsync(token);

        settings.PrimaryColour.Should().BeNull();
    }

    [Fact]
    public async Task ThePrimaryColour_IsStoredByName_AndClearedAgain()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var settingsService = services.GetRequiredService<UserSettingsService>();

        await settingsService.SetPrimaryColourAsync(Colour.Sky, token);

        (await settingsService.GetAsync(token)).PrimaryColour.Should().Be(Colour.Sky);
        (await database.ScalarAsync<string>($"SELECT Settings FROM dbo.Users WHERE Id = {user.Id}")).Should().Contain("\"Sky\"");

        await settingsService.SetPrimaryColourAsync(null, token);

        (await settingsService.GetAsync(token)).PrimaryColour.Should().BeNull();
    }

    [Fact]
    public async Task TheDensity_StartsComfortable_AndIsStoredByName()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var settingsService = services.GetRequiredService<UserSettingsService>();

        (await settingsService.GetAsync(token)).Density.Should().Be(Density.Comfortable);

        await settingsService.SetDensityAsync(Density.Compact, token);

        (await settingsService.GetAsync(token)).Density.Should().Be(Density.Compact);
        (await database.ScalarAsync<string>($"SELECT Settings FROM dbo.Users WHERE Id = {user.Id}")).Should().Contain("\"Compact\"");
    }

    [Fact]
    public async Task TheSummaryCurrency_IsStoredAndClearedAgain_AndOneThatIsNotKnownIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var settingsService = services.GetRequiredService<UserSettingsService>();

        (await settingsService.GetAsync(token)).SummaryCurrency.Should().BeNull();

        await settingsService.SetSummaryCurrencyAsync("GBP", token);

        (await settingsService.GetAsync(token)).SummaryCurrency.Should().Be("GBP");
        (await database.ScalarAsync<string>($"SELECT Settings FROM dbo.Users WHERE Id = {user.Id}")).Should().Contain("\"GBP\"");

        var unknown = () => settingsService.SetSummaryCurrencyAsync("XXX", token);

        await unknown.Should().ThrowAsync<ArgumentException>();
        (await settingsService.GetAsync(token)).SummaryCurrency.Should().Be("GBP");

        await settingsService.SetSummaryCurrencyAsync(null, token);

        (await settingsService.GetAsync(token)).SummaryCurrency.Should().BeNull();
    }

    [Fact]
    public async Task TheSeasonAndMotion_ArePersonal_AndTheSeasonIsStoredByName()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        await using var other = await database.SignInNewUserAsync(token);
        var settingsService = services.GetRequiredService<UserSettingsService>();

        await settingsService.SetSeasonAsync(Season.FirstSnow, true, token);

        var settings = await settingsService.GetAsync(token);
        settings.Season.Should().Be(Season.FirstSnow);
        settings.ReduceMotion.Should().BeTrue();
        (await database.ScalarAsync<string>($"SELECT Settings FROM dbo.Users WHERE Id = {user.Id}")).Should().Contain("\"FirstSnow\"");

        var otherSettings = await other.GetRequiredService<UserSettingsService>().GetAsync(token);
        otherSettings.Season.Should().Be(Season.Automatic);
        otherSettings.ReduceMotion.Should().BeFalse();

        await settingsService.SetSeasonAsync(Season.None, false, token);
        (await settingsService.GetAsync(token)).Season.Should().Be(Season.None);
        await settingsService.SetSeasonAsync(Season.Automatic, false, token);

        settings = await settingsService.GetAsync(token);
        settings.Season.Should().Be(Season.Automatic);
        settings.ReduceMotion.Should().BeFalse();
    }

    [Fact]
    public async Task AUserWithNoSettingsStored_ReadsAsTheDefaults()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var settingsService = services.GetRequiredService<UserSettingsService>();

        // The column's default, which a row written without settings has.
        await database.ScalarAsync<object>($"UPDATE dbo.Users SET Settings = N'{{}}' WHERE Id = {user.Id}");

        var settings = await settingsService.GetAsync(token);
        settings.PrimaryColour.Should().BeNull();
        settings.Season.Should().Be(Season.Automatic);
        settings.ReduceMotion.Should().BeFalse();
    }

    [Fact]
    public async Task SettingsStoredBeforeASettingExisted_ReadItAsItsDefault()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;

        await database.ScalarAsync<int>($"UPDATE dbo.Users SET Settings = N'{{\"PrimaryColour\":\"Park\"}}' WHERE Id = {user.Id}; SELECT 1");

        var settingsService = services.GetRequiredService<UserSettingsService>();
        var settings = await settingsService.GetAsync(token);

        settings.PrimaryColour.Should().Be(Colour.Park);
        settings.Density.Should().Be(Density.Comfortable);
        settings.SummaryCurrency.Should().BeNull();
        settings.Season.Should().Be(Season.Automatic);
        settings.ReduceMotion.Should().BeFalse();

        await settingsService.SetSeasonAsync(Season.Summer, false, token);

        settings = await settingsService.GetAsync(token);
        settings.PrimaryColour.Should().Be(Colour.Park);
        settings.Season.Should().Be(Season.Summer);
    }
}