using Allotment.Domain.Records;
using Allotment.Infrastructure.Statements;

namespace Allotment.Tests.Statements;

public class LloydsStatementReaderTests
{
    private const string Headings = "Transaction Date,Transaction Type,Sort Code,Account Number,Transaction Description,Debit Amount,Credit Amount,Balance";

    // The shape of Lloyds Bank's export, with a made-up account and made-up rows: the newest first, an apostrophe
    // before the sort code, an amount under one with no zero before its point, and a description in quotes.
    private const string MadeUpFile = """
        Transaction Date,Transaction Type,Sort Code,Account Number,Transaction Description,Debit Amount,Credit Amount,Balance
        14/01/2027,BP,'12-34-56,12345678,ROUND UP 0001,.66,,301.59
        13/01/2027,DEB,'12-34-56,12345678,CORNER GROCER,4.34,,302.25
        13/01/2027,BGC,'12-34-56,12345678,"A MADE-UP INSURER, REFUND",,10.62,306.59
        12/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,295.97
        """;

    private readonly LloydsStatementReader _reader = new();

    [Fact]
    public void TheExport_IsRead_TheOldestRowFirst_WithMoneyOutBelowZero()
    {
        var statement = _reader.Read(MadeUpFile);

        statement.Reader.Should().Be("Lloyds Bank");
        statement.Rows.Should().Equal(
            new StatementRow(new DateOnly(2027, 1, 12), "DEB", "RIVER CAFE", -17.00m, 295.97m),
            new StatementRow(new DateOnly(2027, 1, 13), "BGC", "A MADE-UP INSURER, REFUND", 10.62m, 306.59m),
            new StatementRow(new DateOnly(2027, 1, 13), "DEB", "CORNER GROCER", -4.34m, 302.25m),
            new StatementRow(new DateOnly(2027, 1, 14), "BP", "ROUND UP 0001", -0.66m, 301.59m));
    }

    [Fact]
    public void OfTheAccountNumber_OnlyTheLastFourDigitsAreKept()
    {
        _reader.Read(MadeUpFile).AccountNumberEnd.Should().Be("5678");
    }

    [Fact]
    public void AFileWithItsOldestRowFirst_KeepsItsOrder()
    {
        var statement = _reader.Read($"""
            {Headings}
            12/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,295.97
            14/01/2027,BP,'12-34-56,12345678,ROUND UP 0001,.66,,295.31
            """);

        statement.Rows.Select(row => row.Description).Should().Equal("RIVER CAFE", "ROUND UP 0001");
    }

    [Fact]
    public void AFileWithItsHeadingsOnly_HasNoRows_AndNoAccount()
    {
        var statement = _reader.Read(Headings);

        statement.Rows.Should().BeEmpty();
        statement.AccountNumberEnd.Should().BeNull();
    }

    [Fact]
    public void ARowWithNoTypeAndNoBalance_IsReadWithoutThem()
    {
        var statement = _reader.Read($"""
            {Headings}
            12/01/2027,,'12-34-56,12345678,  RIVER CAFE  ,17.00,,
            """);

        statement.Rows.Should().Equal(new StatementRow(new DateOnly(2027, 1, 12), null, "RIVER CAFE", -17.00m, null));
    }

    [Theory]
    [InlineData(Headings, true)]
    [InlineData("\uFEFF" + Headings + "\r\n12/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,295.97", true)]
    [InlineData("transaction date,transaction type,transaction description,debit amount,credit amount,balance", true)]
    [InlineData("Transaction Date,Transaction Type,Merchant/Description,Debit/Credit,Balance", false)]
    [InlineData("Title,Notes", false)]
    [InlineData("", false)]
    public void AFileIsTheReaders_WhenItsFirstLineNamesTheColumns(string text, bool isRead)
    {
        _reader.Reads(text).Should().Be(isRead);
    }

    [Fact]
    public void AFileOfAnotherShape_IsRefused()
    {
        var reading = () => _reader.Read("Transaction Date,Transaction Type,Merchant/Description,Debit/Credit,Balance\n12/01/2027,DEB,RIVER CAFE,-17.00,295.97");

        reading.Should().Throw<FormatException>().WithMessage("*not Lloyds Bank's*Debit Amount*");
    }

    [Theory]
    [InlineData("2027-01-12,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,295.97", "*Row 2*date '2027-01-12'*")]
    [InlineData("12/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,seventeen,,295.97", "*Row 2*'seventeen' as its Debit Amount*")]
    [InlineData("12/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,\"17,00\",,295.97", "*Row 2*'17,00' as its Debit Amount*")]
    [InlineData("12/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,,,295.97", "*Row 2*neither a debit nor a credit*")]
    [InlineData("12/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,about 300", "*Row 2*'about 300' as its Balance*")]
    public void ARowThatCannotBeRead_IsNamedByItsNumber(string row, string message)
    {
        var reading = () => _reader.Read(Headings + "\r\n" + row);

        reading.Should().Throw<FormatException>().WithMessage(message);
    }

    [Fact]
    public void RowsOfTwoAccounts_AreRefused()
    {
        var reading = () => _reader.Read($"""
            {Headings}
            14/01/2027,BP,'12-34-56,12345678,ROUND UP 0001,.66,,301.59
            13/01/2027,DEB,'65-43-21,87654321,CORNER GROCER,4.34,,88.00
            """);

        reading.Should().Throw<FormatException>().WithMessage("*Row 3*another account*");
    }
}