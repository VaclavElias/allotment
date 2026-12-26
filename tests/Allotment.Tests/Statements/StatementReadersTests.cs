using Allotment.Infrastructure.Statements;

namespace Allotment.Tests.Statements;

public class StatementReadersTests
{
    private readonly StatementReaders _readers = new([new LloydsStatementReader(), new LloydsCreditCardStatementReader(), new SlovenskaSporitelnaStatementReader()]);

    [Fact]
    public void AFile_IsReadByTheReaderItBelongsTo()
    {
        var statement = _readers.Read("""
            Transaction Date,Transaction Type,Sort Code,Account Number,Transaction Description,Debit Amount,Credit Amount,Balance
            12/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,295.97
            """);

        statement.Reader.Should().Be("Lloyds Bank");
        statement.Currency.Should().BeNull();
        statement.Rows.Should().ContainSingle().Which.Amount.Should().Be(-17.00m);
    }

    [Fact]
    public void ACreditCardsFile_IsReadByItsOwnReader_WithWhatWasSpentBelowZero()
    {
        var statement = _readers.Read("""
            "Transaction Date","Transaction Cleared Date","Transaction Type","Transaction Description","Transaction Amount"
            "11/01/2027","13/01/2027","Not Available","HILL BOOKSHOP","12.99"
            """);

        statement.Reader.Should().Be("Lloyds Bank");
        statement.AccountNumberEnd.Should().BeNull();
        statement.Rows.Should().ContainSingle().Which.Amount.Should().Be(-12.99m);
    }

    [Fact]
    public void AFileOfAnotherBank_IsReadByItsOwnReader()
    {
        var statement = _readers.Read("""
            Dátum splatnosti,Suma,Mena,Partner,Popis transakcie,Typ transakcie
            12.01.2027,"-18,00",EUR,Vodáreň Dolina a.s.,Trvalý príkaz,SEPA platba trvalým príkazom
            """);

        statement.Reader.Should().Be("Slovenská sporiteľňa");
        statement.Currency.Should().Be("EUR");
        statement.Rows.Should().ContainSingle().Which.Amount.Should().Be(-18.00m);
    }

    [Theory]
    [InlineData("Title,Notes\nPaint,then varnish")]
    [InlineData("Transaction Date,Transaction Type,Merchant/Description,Debit/Credit,Balance\n12/01/2027,DEB,RIVER CAFE,-17.00,295.97")]
    [InlineData("!Type:Bank\nD12/01/2027\nPRIVER CAFE\nT-17.00\n^")]
    [InlineData("")]
    public void AFileNoReaderKnows_IsRefused_WithWhatIsRead(string text)
    {
        var reading = () => _readers.Read(text);

        reading.Should().Throw<FormatException>().WithMessage("*not a statement file*Lloyds Bank (Export transactions, as CSV); Lloyds Bank (Export of a credit card's transactions, as CSV); Slovenská sporiteľňa (Export of transactions, as CSV)*");
    }
}