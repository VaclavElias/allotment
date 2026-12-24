using System.Globalization;
using Allotment.Domain.Records;

namespace Allotment.Tests.Domain;

public class RecordSearchTests
{
    [Fact]
    public void ASearch_IsItsWords_WithNoneForNothingTyped_AndNoMoreThanItLooksFor()
    {
        RecordSearch.Words(null).Should().BeEmpty();
        RecordSearch.Words("   ").Should().BeEmpty();
        RecordSearch.Words("  corner   GROCER\t41.20 ").Should().Equal("corner", "GROCER", "41.20");
        RecordSearch.Words("one two three four five six seven eight").Should().HaveCount(RecordSearch.MaxWords).And.EndWith("six");
    }

    [Theory]
    [InlineData("41.20", "41.2")]
    [InlineData("41,20", "41.2")]
    [InlineData("-41.20", "41.2")]
    [InlineData("75", "75")]
    [InlineData("0001", "1")]
    public void AWordThatIsANumber_IsAnAmount_WithoutItsSign(string word, string amount)
    {
        RecordSearch.Amount(word).Should().Be(decimal.Parse(amount, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("grocer")]
    [InlineData("0")]
    [InlineData("0,00")]
    [InlineData("1,234.50")]
    [InlineData("12a")]
    [InlineData("1e3")]
    public void AWordThatIsNoNumber_OrIsZero_IsNoAmount(string word)
    {
        RecordSearch.Amount(word).Should().BeNull();
    }
}