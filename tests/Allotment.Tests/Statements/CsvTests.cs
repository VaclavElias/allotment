using Allotment.Infrastructure;

namespace Allotment.Tests.Statements;

public class CsvTests
{
    [Fact]
    public void WhatIsWritten_IsReadBackAsItWas()
    {
        List<string[]> rows =
        [
            ["Title", "Notes"],
            ["Plain", ""],
            ["A comma, a \"quote\"", "Two\r\nlines\nand a third"],
            [" spaces kept ", "žluťoučký kůň"],
            ["=SUM(A1)", "- a list\n- of two"],
            ["'=kept apostrophe", "+44 20 7946 0000"],
            ["@home", "'just a quote"]
        ];

        var read = Csv.Read(Csv.Write(rows));

        read.Should().BeEquivalentTo(rows, options => options.WithStrictOrdering());
    }

    [Fact]
    public void ACellThatASpreadsheetWouldRun_IsWrittenAsText()
    {
        var written = Csv.Write([["=1+1", "-2", "plain"]]);

        written.Should().Be("'=1+1,'-2,plain\r\n");
    }

    [Fact]
    public void Reading_TakesEitherLineBreak_SkipsEmptyLines_AndTheByteOrderMark()
    {
        var read = Csv.Read("\uFEFFTitle,Done\n\nFirst,yes\r\n\r\n\"Second, with a comma\",\n");

        read.Should().BeEquivalentTo<string[]>([["Title", "Done"], ["First", "yes"], ["Second, with a comma", ""]], options => options.WithStrictOrdering());
    }

    [Fact]
    public void Reading_TakesALastRowWithoutALineBreak_AndAQuoteLeftOpen()
    {
        Csv.Read("Title\nLast").Should().BeEquivalentTo<string[]>([["Title"], ["Last"]]);
        Csv.Read("Title\n\"never closed").Should().BeEquivalentTo<string[]>([["Title"], ["never closed"]]);
    }

    [Fact]
    public void Reading_TakesSemicolonsOrTabs_WhenTheFirstLineHasMoreOfThem()
    {
        var read = Csv.Read("Title;Notes;Projects\r\nPaint, then varnish;\"one; two\";Home\r\n");

        read.Should().BeEquivalentTo<string[]>([["Title", "Notes", "Projects"], ["Paint, then varnish", "one; two", "Home"]], options => options.WithStrictOrdering());

        Csv.Read("Title\tDone\nFirst, second\tyes").Should().BeEquivalentTo<string[]>([["Title", "Done"], ["First, second", "yes"]], options => options.WithStrictOrdering());
        Csv.Read("Title\nOne; two; three").Should().BeEquivalentTo<string[]>([["Title"], ["One; two; three"]]);
    }
}