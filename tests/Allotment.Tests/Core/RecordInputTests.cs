namespace Allotment.Tests.Core;

/// <summary>
/// What the record's dialog sends checks itself (D53): the sentences <see cref="RecordInput.Refusal"/>,
/// <see cref="RecordNotes"/> and <see cref="TypedText"/> give, with no database.
/// </summary>
public class RecordInputTests
{
    private static readonly DateOnly _day = new(2027, 1, 12);

    [Theory]
    [InlineData("Corner Grocer", -41.20, null, "GBP")]
    [InlineData("  Corner Grocer  ", 0.01, "  A note  ", "GBP")]
    [InlineData("A yen", 1, null, "JPY")]
    public void ARecordThatCanBeStored_IsNotRefused(string description, double amount, string? note, string currency)
    {
        new RecordInput { Date = _day, Description = description, Amount = (decimal)amount, Note = note }.Refusal(currency).Should().BeNull();
    }

    [Theory]
    [InlineData("", 10, "GBP", "*description*between 1 and*")]
    [InlineData("   ", 10, "GBP", "*description*between 1 and*")]
    [InlineData("Nothing", 0, "GBP", "*not zero*")]
    [InlineData("Less than a penny", 0.004, "GBP", "*not zero*")]
    [InlineData("Less than a yen", 0.4, "JPY", "*not zero*")]
    public void ARecordThatCannotBeStored_IsRefusedWithItsSentence(string description, double amount, string currency, string sentence)
    {
        new RecordInput { Date = _day, Description = description, Amount = (decimal)amount }.Refusal(currency).Should().Match(sentence);
    }

    [Fact]
    public void ADescriptionAndANote_AreNoLongerThanTheirColumns()
    {
        var input = new RecordInput { Date = _day, Description = new string('d', Record.DescriptionMaxLength), Amount = -1m, Note = new string('n', Record.NoteMaxLength) };

        input.Refusal("GBP").Should().BeNull();
        (input with { Description = input.Description + "d" }).Refusal("GBP").Should().Match("*description*");
        (input with { Note = input.Note + "n" }).Refusal("GBP").Should().Match("*note*at most*");
        (input with { Note = $"  {input.Note}  " }).Refusal("GBP").Should().BeNull("the blanks around a note are taken off first");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("  With a friend ", "With a friend")]
    public void ANote_IsStoredTrimmed_AndAnEmptyOneIsNone(string? typed, string? stored)
    {
        RecordNotes.Of(typed).Should().Be(stored);
        RecordNotes.Refusal(typed).Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("123456")]
    public void ATextThatMustBeThere_IsRefusedWhenItIsEmptyOrTooLong(string? text)
    {
        TypedText.Refusal(text, 5, "plot name").Should().Be("A plot name has between 1 and 5 characters.");
        TypedText.Refusal(" 12345 ", 5, "plot name").Should().BeNull();
    }
}