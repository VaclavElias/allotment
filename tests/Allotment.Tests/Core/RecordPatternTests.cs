namespace Allotment.Tests.Core;

public class RecordPatternTests
{
    [Theory]
    [InlineData("CORNER GROCER", "CORNER GROCER", true)]
    [InlineData("corner grocer", "CORNER GROCER CD 0001", true)]
    [InlineData("Corner  Grocer", "THE CORNER    GROCER", true)]
    [InlineData("  grocer ", "CORNER GROCER", true)]
    [InlineData("kaviareň", "KAVIAREŇ POD LIPOU", true)]
    [InlineData("kaviaren", "Kaviareň pod lipou", true)]
    [InlineData("Vymyslený Suséd", "VYMYSLENY SÚSED - ODOSLANÁ PLATBA", true)]
    [InlineData("GROCER CORNER", "CORNER GROCER", false)]
    [InlineData("RIVER CAFE", "CORNER GROCER", false)]
    public void APattern_FindsItsTextInADescription_WhateverTheCaseTheAccentsAndTheSpaces(string contains, string description, bool isFound)
    {
        new RecordPattern(contains).Matches(description, -4.34m).Should().Be(isFound);
    }

    [Theory]
    [InlineData("corner grocer", true)]
    [InlineData(" noodle bar ,, river cafe, ", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(" , ,", false)]
    public void ARulesText_HasWordsToLookFor(string? text, bool isTaken)
    {
        (RecordPattern.Refusal(text) is null).Should().Be(isTaken);
    }

    [Fact]
    public void ARulesText_IsNoLongerThanItsColumn_OnceItsPhrasesAreJoined()
    {
        var longest = new string('w', RecordRule.ContainsMaxLength);

        RecordPattern.Refusal(longest).Should().BeNull();
        RecordPattern.Refusal($"  {longest} ,, ").Should().BeNull("blanks and empty phrases do not count");
        RecordPattern.Refusal(longest + "w").Should().Match("*words to look for*200 characters at most*");
    }

    [Theory]
    [InlineData("noodle bar, river cafe", "RIVER CAFE 0001", true)]
    [InlineData("noodle bar , ,river  cafe,", "THE NOODLE BAR", true)]
    [InlineData("noodle bar, river cafe", "NOODLE CAFE", false)]
    [InlineData("noodle bar, river cafe", "CORNER GROCER", false)]
    [InlineData("made-up insurer refund", "A MADE-UP INSURER, REFUND", true)]
    public void APatternOfSeveralPhrases_FindsADescriptionThatHasAnyOfThem(string contains, string description, bool isFound)
    {
        new RecordPattern(contains).Matches(description, -4.34m).Should().Be(isFound);
    }

    [Fact]
    public void ATextIsItsPhrases_EachOnce_WithCommasBetweenThem()
    {
        var phrases = RecordPattern.Phrases(" Corner  Grocer, river cafe ,, CORNER GROCER , Kaviareň,kaviaren");

        phrases.Should().Equal("Corner Grocer", "river cafe", "Kaviareň");
        RecordPattern.Join(phrases).Should().Be("Corner Grocer, river cafe, Kaviareň");
        RecordPattern.Phrases(" , ,").Should().BeEmpty();
        RecordPattern.AreSame("Corner  Grocer", " corner grocer").Should().BeTrue();
        RecordPattern.AreSame("corner grocer", "grocer").Should().BeFalse();
        RecordPattern.LengthOf("  Corner   Grocer ").Should().Be(13);
        RecordPattern.PhraseOf("A MADE-UP INSURER,  REFUND").Should().Be("A MADE-UP INSURER REFUND");
    }

    [Fact]
    public void APattern_SaysTheLongestPhraseItFoundARecordBy()
    {
        var pattern = new RecordPattern("grocer, corner grocer, river cafe", RecordDirection.Out);

        pattern.Found("THE CORNER GROCER", -4.34m).Should().Be("corner grocer");
        pattern.Found("THE OTHER GROCER", -4.34m).Should().Be("grocer");
        pattern.Found("A MADE-UP BAKER", -4.34m).Should().BeNull();
        pattern.Found("THE CORNER GROCER", 4.34m).Should().BeNull("the pattern is about money out");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" , ")]
    public void APatternWithNoText_FindsNothing(string contains)
    {
        new RecordPattern(contains).Matches("CORNER GROCER", -4.34m).Should().BeFalse();
    }

    [Theory]
    [InlineData(RecordDirection.Any, -4.34, true)]
    [InlineData(RecordDirection.Any, 4.34, true)]
    [InlineData(RecordDirection.Out, -4.34, true)]
    [InlineData(RecordDirection.Out, 4.34, false)]
    [InlineData(RecordDirection.In, 4.34, true)]
    [InlineData(RecordDirection.In, -4.34, false)]
    [InlineData(RecordDirection.In, 0, false)]
    [InlineData(RecordDirection.Out, 0, false)]
    public void APatternForOneWay_FindsOnlyMoneyThatWentThatWay(RecordDirection direction, double amount, bool isFound)
    {
        new RecordPattern("grocer", direction).Matches("CORNER GROCER", (decimal)amount).Should().Be(isFound);
    }
}