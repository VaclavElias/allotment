namespace Allotment.Tests.Core;

public class ChangeResultTests
{
    [Fact]
    public void AChangeOfOneRow_SaysHowItEnded_AndOnlyARefusalHasASentence()
    {
        ChangeResult.Stored.Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Stored, IsStored = true, Changed = 1, Left = 0, MadeId = (int?)null, Refusal = (string?)null });
        ChangeResult.Unchanged.Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Unchanged, IsStored = false, Changed = 0 });
        ChangeResult.ChangedMeanwhile.Outcome.Should().Be(ChangeOutcome.ChangedMeanwhile);
        ChangeResult.Gone.Outcome.Should().Be(ChangeOutcome.Gone);
        ChangeResult.ReadOnly.Outcome.Should().Be(ChangeOutcome.ReadOnly);

        var refused = ChangeResult.Refused("A note has at most 500 characters.");

        refused.Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Refused, IsStored = false, Refusal = "A note has at most 500 characters." });
        refused.Should().Be(ChangeResult.Refused("A note has at most 500 characters."), "two answers that say the same are the same");
        refused.Should().NotBe(ChangeResult.Refused("Another sentence."));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ARefusal_HasItsSentence(string? sentence)
    {
        var refuse = () => ChangeResult.Refused(sentence!);

        refuse.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ACreate_SaysWhatItMade_OrWhatHeldItAlready()
    {
        ChangeResult.Made(7).Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Stored, MadeId = (int?)7, Changed = 1 });
        ChangeResult.Had(7).Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Unchanged, MadeId = (int?)7, Changed = 0 });
    }

    [Theory]
    [InlineData(3, 0, ChangeOutcome.Stored)]
    [InlineData(1, 2, ChangeOutcome.Stored)]
    [InlineData(0, 2, ChangeOutcome.Gone)]
    [InlineData(0, 0, ChangeOutcome.Unchanged)]
    public void AChangeOverSeveralRows_SaysHowManyItChangedAndHowManyItLeft(int changed, int left, ChangeOutcome outcome)
    {
        ChangeResult.Of(changed, left).Should().BeEquivalentTo(new { Outcome = outcome, Changed = changed, Left = left });
    }

    [Fact]
    public void OneRowChangedAndNoneLeft_IsTheChangeOfOneRow()
    {
        ChangeResult.Of(1, 0).Should().Be(ChangeResult.Stored);
        ChangeResult.Of(0, 0).Should().Be(ChangeResult.Unchanged);
        ChangeResult.Of(0, 1).Should().NotBe(ChangeResult.Gone, "it says how many it left");
    }
}