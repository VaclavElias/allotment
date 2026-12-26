using Allotment.Domain.Records;
using Allotment.Infrastructure.Statements;

namespace Allotment.Tests.Statements;

public class LloydsCreditCardStatementReaderTests
{
    private const string Headings = "\"Transaction Date\",\"Transaction Cleared Date\",\"Transaction Type\",\"Transaction Description\",\"Transaction Amount\"";

    // The shape of Lloyds Bank's export of a credit card, with made-up rows: the newest first, every value in
    // quotes, what was spent above zero and a payment to the card below it, and an amount with no zeros at its end.
    private const string MadeUpFile = """
        "Transaction Date","Transaction Cleared Date","Transaction Type","Transaction Description","Transaction Amount"
        "14/01/2027","14/01/2027","","PAYMENT RECEIVED - THAN","-120.5"
        "13/01/2027","14/01/2027","","NON-STERLING PURCHASE F","1.47"
        "13/01/2027","14/01/2027","Not Available","A MADE-UP CHARITY","50"
        "11/01/2027","13/01/2027","Online/phone/mail order purchase","HILL BOOKSHOP, ONLINE","12.99"
        """;

    private readonly LloydsCreditCardStatementReader _reader = new();

    [Fact]
    public void TheExport_IsRead_TheOldestRowFirst_WithWhatWasSpentBelowZero_OnTheDayOfThePurchase()
    {
        var statement = _reader.Read(MadeUpFile);

        statement.Reader.Should().Be("Lloyds Bank");
        statement.Rows.Should().Equal(
            new StatementRow(new DateOnly(2027, 1, 11), null, "HILL BOOKSHOP, ONLINE", -12.99m, null),
            new StatementRow(new DateOnly(2027, 1, 13), null, "A MADE-UP CHARITY", -50m, null),
            new StatementRow(new DateOnly(2027, 1, 13), null, "NON-STERLING PURCHASE F", -1.47m, null),
            new StatementRow(new DateOnly(2027, 1, 14), null, "PAYMENT RECEIVED - THAN", 120.5m, null));
    }

    [Fact]
    public void TheFile_NamesNoCard_NoCurrency_AndNoBalance()
    {
        var statement = _reader.Read(MadeUpFile);

        statement.AccountNumberEnd.Should().BeNull();
        statement.Currency.Should().BeNull();
        statement.Rows.Should().OnlyContain(row => row.Balance == null);
    }

    [Fact]
    public void ARowReadAgain_HasTheSameKey_WhateverTheBankSaysOfItsTypeAndOfTheDayItCleared()
    {
        var first = _reader.Read($"""
            {Headings}
            "13/01/2027","","","A MADE-UP CHARITY","50"
            """);
        var later = _reader.Read($"""
            {Headings}
            "13/01/2027","14/01/2027","Online/phone/mail order purchase","A MADE-UP CHARITY","50.00"
            """);

        later.Rows.Single().Key.Should().Be(first.Rows.Single().Key);
    }

    [Fact]
    public void AFileWithItsOldestRowFirst_KeepsItsOrder()
    {
        var statement = _reader.Read($"""
            {Headings}
            "11/01/2027","13/01/2027","Not Available","HILL BOOKSHOP","12.99"
            "14/01/2027","14/01/2027","","PAYMENT RECEIVED - THAN","-120.5"
            """);

        statement.Rows.Select(row => row.Description).Should().Equal("HILL BOOKSHOP", "PAYMENT RECEIVED - THAN");
    }

    [Fact]
    public void AFileWithItsHeadingsOnly_HasNoRows()
    {
        _reader.Read(Headings).Rows.Should().BeEmpty();
    }

    [Theory]
    [InlineData(Headings, true)]
    [InlineData("\uFEFF" + Headings + "\r\n\"11/01/2027\",\"13/01/2027\",\"\",\"HILL BOOKSHOP\",\"12.99\"", true)]
    [InlineData("transaction date,transaction cleared date,transaction description,transaction amount", true)]
    [InlineData("Transaction Date,Transaction Type,Sort Code,Account Number,Transaction Description,Debit Amount,Credit Amount,Balance", false)]
    [InlineData("Transaction Date,Transaction Type,Transaction Description,Transaction Amount", false)]
    [InlineData("Title,Notes", false)]
    [InlineData("", false)]
    public void AFileIsTheReaders_WhenItsFirstLineNamesTheColumns(string text, bool isRead)
    {
        _reader.Reads(text).Should().Be(isRead);
    }

    [Fact]
    public void TheFileOfACurrentAccount_IsNotTheCardsReaders_NorTheCardsFileTheOthers()
    {
        new LloydsStatementReader().Reads(MadeUpFile).Should().BeFalse();

        var reading = () => _reader.Read("Transaction Date,Transaction Type,Sort Code,Account Number,Transaction Description,Debit Amount,Credit Amount,Balance\n12/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,295.97");

        reading.Should().Throw<FormatException>().WithMessage("*not Lloyds Bank's*credit card*Transaction Cleared Date*");
    }

    [Theory]
    [InlineData("\"2027-01-11\",\"13/01/2027\",\"\",\"HILL BOOKSHOP\",\"12.99\"", "*Row 2*date '2027-01-11'*")]
    [InlineData("\"11/01/2027\",\"13/01/2027\",\"\",\"HILL BOOKSHOP\",\"twelve\"", "*Row 2*'twelve' as its Transaction Amount*")]
    [InlineData("\"11/01/2027\",\"13/01/2027\",\"\",\"HILL BOOKSHOP\",\"12,99\"", "*Row 2*'12,99' as its Transaction Amount*")]
    [InlineData("\"11/01/2027\",\"13/01/2027\",\"\",\"HILL BOOKSHOP\",\"\"", "*Row 2*'' as its Transaction Amount*")]
    public void ARowThatCannotBeRead_IsNamedByItsNumber(string row, string message)
    {
        var reading = () => _reader.Read(Headings + "\r\n" + row);

        reading.Should().Throw<FormatException>().WithMessage(message);
    }
}