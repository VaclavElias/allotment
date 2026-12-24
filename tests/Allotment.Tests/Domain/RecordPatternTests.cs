using Allotment.Domain.Records;

namespace Allotment.Tests.Domain;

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
    [InlineData("")]
    [InlineData("   ")]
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