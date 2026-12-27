namespace Allotment.Tests;

public class SeasonTests
{
    [Theory]
    [InlineData(1, Season.FirstSnow)]
    [InlineData(2, Season.FirstSnow)]
    [InlineData(3, Season.Spring)]
    [InlineData(4, Season.Spring)]
    [InlineData(5, Season.Spring)]
    [InlineData(6, Season.Summer)]
    [InlineData(7, Season.Summer)]
    [InlineData(8, Season.Summer)]
    [InlineData(9, Season.Autumn)]
    [InlineData(10, Season.Autumn)]
    [InlineData(11, Season.Autumn)]
    [InlineData(12, Season.FirstSnow)]
    public void Automatic_FollowsTheCalendar(int month, Season expected)
    {
        var day = new DateOnly(2026, month, 1);

        new UserSettings().SeasonOn(day, Season.Automatic).Should().Be(expected);
    }

    [Theory]
    [InlineData(Season.Automatic, Season.Autumn, Season.Autumn)]
    [InlineData(Season.Spring, Season.Autumn, Season.Spring)]
    [InlineData(Season.Summer, Season.Automatic, Season.Summer)]
    [InlineData(Season.None, Season.Automatic, Season.None)]
    [InlineData(Season.None, Season.Spring, Season.None)]
    [InlineData(Season.Autumn, Season.None, Season.None)]
    public void APersonalChoice_WinsUnlessTheSiteTurnsTheParkOff(Season choice, Season site, Season expected)
    {
        var settings = new UserSettings { Season = choice };

        settings.SeasonOn(new DateOnly(1970, 1, 1), site).Should().Be(expected);
    }
}