using System.Globalization;
using Allotment.Domain.Records;
using Allotment.Infrastructure.Statements;

namespace Allotment.Tests.Statements;

public class SlovenskaSporitelnaStatementReaderTests
{
    private const string Headings = "Vlastný názov účtu,Vlastný IBAN,Dátum splatnosti,Suma,Mena,Partner,IBAN partnera,BIC SWIFT kód banky partnera,Číslo účtu partnera,CC kód banky partnera,Popis transakcie,Typ transakcie,Konštantný symbol,Špecifický symbol,Variabilný symbol";

    private const string FewHeadings = "Dátum splatnosti,Suma,Mena,Partner,Popis transakcie,Typ transakcie";

    // The shape of Slovenská sporiteľňa's export, with a made-up account, made-up partners and made-up rows: the
    // newest first, a comma as the decimal mark, a partner with a comma in its name and a variable symbol.
    private const string MadeUpFile = """
        Vlastný názov účtu,Vlastný IBAN,Dátum splatnosti,Suma,Mena,Partner,IBAN partnera,BIC SWIFT kód banky partnera,Číslo účtu partnera,CC kód banky partnera,Popis transakcie,Typ transakcie,Konštantný symbol,Špecifický symbol,Variabilný symbol
        Bežný účet,SK0000000000000012345678,14.01.2027,"-41,20",EUR,"Mlyn a pekáreň, s.r.o.",SK0000000000000087654321,MADESKBX,SK0000000000000087654321,,Odoslané inkaso,SEPA inkaso (platiteľ),,,
        Bežný účet,SK0000000000000012345678,13.01.2027,"250,00",EUR,Jana Vymyslená,SK0000000000000011112222,MADESKBX,SK0000000000000011112222,,Prijatá platba,Prijatá SEPA platba,,,
        Bežný účet,SK0000000000000012345678,12.01.2027,"-18,00",EUR,Vodáreň Dolina a.s.,SK0000000000000033334444,,SK0000000000000033334444,,Trvalý príkaz,SEPA platba trvalým príkazom,,,7001234
        """;

    // The same file as it is without quotes around its values, where the decimal mark and the comma in a name
    // stand among the commas between the values.
    private static readonly string _madeUpFileWithoutQuotes = MadeUpFile.Replace("\"", "");

    private static readonly StatementRow[] _madeUpRows =
    [
        new(new DateOnly(2027, 1, 12), "SEPA platba trvalým príkazom", "Vodáreň Dolina a.s. - Trvalý príkaz - VS 7001234", -18.00m, null),
        new(new DateOnly(2027, 1, 13), "Prijatá SEPA platba", "Jana Vymyslená - Prijatá platba", 250.00m, null),
        new(new DateOnly(2027, 1, 14), "SEPA inkaso (platiteľ)", "Mlyn a pekáreň, s.r.o. - Odoslané inkaso", -41.20m, null),
    ];

    private readonly SlovenskaSporitelnaStatementReader _reader = new();

    [Fact]
    public void TheExport_IsRead_TheOldestRowFirst_WithMoneyOutBelowZero()
    {
        var statement = _reader.Read(MadeUpFile);

        statement.Reader.Should().Be("Slovenská sporiteľňa");
        statement.Rows.Should().Equal(_madeUpRows);
    }

    [Fact]
    public void AFileWithoutQuotes_IsReadAsTheOneWithThem()
    {
        _madeUpFileWithoutQuotes.Should().NotContain("\"");

        _reader.Read(_madeUpFileWithoutQuotes).Rows.Should().Equal(_madeUpRows);
    }

    [Fact]
    public void TheExportWithSemicolonsAndQuotes_IsRead_WithACardPaymentNamedByItsShop()
    {
        var statement = _reader.Read("""
            "Vlastný IBAN";"Dátum splatnosti";"Suma";"Mena";"Partner";"IBAN partnera";"BIC SWIFT kód banky partnera";"Číslo účtu partnera";"CC kód banky partnera";"Popis transakcie";"Miesto použitia karty";"Typ transakcie";"Variabilný symbol"
            "SK0000000000000012345678";"14.01.2027";"-3,80";"EUR";"KAVIAREN  POD VEZOU";"";"";"";"";"";"Dolina, SK";"Platba kartou";""
            "SK0000000000000012345678";"12.01.2027";"-18,00";"EUR";"Vodáreň Dolina, a.s.";"SK0000000000000033334444";"MADESKBX";"SK0000000000000033334444";"";"Trvalý príkaz";"";"SEPA platba trvalým príkazom";"7001234"
            """);

        statement.AccountNumberEnd.Should().Be("5678");
        statement.Rows.Should().Equal(
            new StatementRow(new DateOnly(2027, 1, 12), "SEPA platba trvalým príkazom", "Vodáreň Dolina, a.s. - Trvalý príkaz - VS 7001234", -18.00m, null),
            new StatementRow(new DateOnly(2027, 1, 14), "Platba kartou", "KAVIAREN  POD VEZOU", -3.80m, null));
    }

    [Theory]
    [InlineData(';')]
    [InlineData('\t')]
    public void AFileWithSemicolonsOrTabsBetweenItsValues_IsRead(char separator)
    {
        var statement = _reader.Read($"""
            {FewHeadings.Replace(',', separator)}
            12.01.2027,-18%00,EUR,Vodáreň Dolina a.s.,Trvalý príkaz,SEPA platba trvalým príkazom
            """.Replace(',', separator).Replace('%', ','));

        statement.Rows.Should().Equal(new StatementRow(new DateOnly(2027, 1, 12), "SEPA platba trvalým príkazom", "Vodáreň Dolina a.s. - Trvalý príkaz", -18.00m, null));
    }

    [Fact]
    public void OfTheAccountNumber_OnlyTheLastFourDigitsAreKept_AndTheCurrencyIsTheFiles()
    {
        var statement = _reader.Read(MadeUpFile);

        statement.AccountNumberEnd.Should().Be("5678");
        statement.Currency.Should().Be("EUR");
    }

    [Fact]
    public void AFileWithOnlyTheColumnsThatAreRead_IsRead_WithNoAccount()
    {
        var statement = _reader.Read($"""
            {FewHeadings}
            12.01.2027,"-18,00",eur,Vodáreň Dolina a.s.,Trvalý príkaz,SEPA platba trvalým príkazom
            """);

        statement.AccountNumberEnd.Should().BeNull();
        statement.Currency.Should().Be("EUR");
        statement.Rows.Should().Equal(new StatementRow(new DateOnly(2027, 1, 12), "SEPA platba trvalým príkazom", "Vodáreň Dolina a.s. - Trvalý príkaz", -18.00m, null));
    }

    [Fact]
    public void AFileWithItsHeadingsOnly_HasNoRows_NoAccountAndNoCurrency()
    {
        var statement = _reader.Read(Headings);

        statement.Rows.Should().BeEmpty();
        statement.AccountNumberEnd.Should().BeNull();
        statement.Currency.Should().BeNull();
    }

    [Fact]
    public void AFileWithItsOldestRowFirst_KeepsItsOrder()
    {
        var statement = _reader.Read($"""
            {FewHeadings}
            12.01.2027,"-18,00",EUR,Vodáreň Dolina a.s.,Trvalý príkaz,SEPA platba trvalým príkazom
            14.01.2027,"-41,20",EUR,Mlyn a pekáreň,Odoslané inkaso,SEPA inkaso (platiteľ)
            """);

        statement.Rows.Select(row => row.Amount).Should().Equal(-18.00m, -41.20m);
    }

    [Fact]
    public void ARowOfNothing_IsLeftOut()
    {
        var statement = _reader.Read($"""
            {FewHeadings}
            14.01.2027,"-41,20",EUR,Mlyn a pekáreň,Odoslané inkaso,SEPA inkaso (platiteľ)
            13.01.2027,"0,00",EUR,,"Poplatok za účet, zľava za vernosť",Poplatok
            """);

        statement.Rows.Should().ContainSingle().Which.Amount.Should().Be(-41.20m);
    }

    [Theory]
    [InlineData("Mlyn a pekáreň", "Odoslané inkaso", "SEPA inkaso (platiteľ)", "Mlyn a pekáreň - Odoslané inkaso")]
    [InlineData("Mlyn a pekáreň", "", "SEPA inkaso (platiteľ)", "Mlyn a pekáreň")]
    [InlineData("", "Poplatok za účet", "Poplatok", "Poplatok za účet")]
    [InlineData("", "", "Investičné služby", "Investičné služby")]
    [InlineData("", "", "", "")]
    public void TheDescription_IsThePartnerAndTheBanksDescription_OrElseTheType(string partner, string description, string type, string expected)
    {
        var statement = _reader.Read($"{FewHeadings}\r\n12.01.2027,\"-18,00\",EUR,{partner},{description},{type}");

        var row = statement.Rows.Should().ContainSingle().Subject;
        row.Description.Should().Be(expected);
        row.BankType.Should().Be(type.Length > 0 ? type : null);
    }

    [Theory]
    [InlineData("-41,20", "-41.20")]
    [InlineData("250,00", "250")]
    [InlineData("7", "7")]
    [InlineData("12.50", "12.50")]
    [InlineData("-1 250,00", "-1250")]
    [InlineData("-1\u00A0250,00", "-1250")]
    public void AnAmount_HasACommaAsItsDecimalMark_AndMayHaveSpacesBetweenItsThousands(string amount, string expected)
    {
        var statement = _reader.Read($"{FewHeadings}\r\n12.01.2027,\"{amount}\",EUR,Vodáreň Dolina a.s.,Trvalý príkaz,Platba");

        statement.Rows.Should().ContainSingle().Which.Amount.Should().Be(decimal.Parse(expected, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(Headings, true)]
    [InlineData(FewHeadings, true)]
    [InlineData("\uFEFF" + FewHeadings + "\r\n12.01.2027,\"-18,00\",EUR,Vodáreň Dolina a.s.,Trvalý príkaz,Platba", true)]
    [InlineData("dátum splatnosti;suma;mena;partner;popis transakcie;typ transakcie", true)]
    [InlineData("Dátum splatnosti,Mena,Partner,Popis transakcie,Typ transakcie", false)]
    [InlineData("Transaction Date,Transaction Type,Sort Code,Account Number,Transaction Description,Debit Amount,Credit Amount,Balance", false)]
    [InlineData("", false)]
    public void AFileIsTheReaders_WhenItsFirstLineNamesTheColumns(string text, bool isRead)
    {
        _reader.Reads(text).Should().Be(isRead);
    }

    [Fact]
    public void AFileOfAnotherShape_IsRefused()
    {
        var reading = () => _reader.Read("Dátum splatnosti,Mena,Partner\n12.01.2027,EUR,Vodáreň Dolina a.s.");

        reading.Should().Throw<FormatException>().WithMessage("*not Slovenská sporiteľňa's*Suma*");
    }

    [Theory]
    [InlineData("2027-01-12,\"-18,00\",EUR,Vodáreň Dolina a.s.,Trvalý príkaz,Platba", "*Row 2*date '2027-01-12'*")]
    [InlineData("12.01.2027,osemnásť,EUR,Vodáreň Dolina a.s.,Trvalý príkaz,Platba", "*Row 2*'osemnásť' as its Suma*")]
    [InlineData("12.01.2027,,EUR,Vodáreň Dolina a.s.,Trvalý príkaz,Platba", "*Row 2*'' as its Suma*")]
    [InlineData("12.01.2027,\"1.250,00\",EUR,Vodáreň Dolina a.s.,Trvalý príkaz,Platba", "*Row 2*'1.250,00' as its Suma*")]
    [InlineData("12.01.2027,-18,00,EUR,Mlyn,pekáreň,Trvalý príkaz,Platba", "*Row 2*more values than the file has headings*Dvojité úvodzovky*")]
    public void ARowThatCannotBeRead_IsNamedByItsNumber(string row, string message)
    {
        var reading = () => _reader.Read(FewHeadings + "\r\n" + row);

        reading.Should().Throw<FormatException>().WithMessage(message);
    }

    [Fact]
    public void RowsOfTwoAccounts_AreRefused()
    {
        var reading = () => _reader.Read($"""
            Vlastný IBAN,{FewHeadings}
            SK0000000000000012345678,14.01.2027,"-41,20",EUR,Mlyn a pekáreň,Odoslané inkaso,SEPA inkaso (platiteľ)
            SK0000000000000099990000,13.01.2027,"250,00",EUR,Jana Vymyslená,Prijatá platba,Prijatá SEPA platba
            """);

        reading.Should().Throw<FormatException>().WithMessage("*Row 3*another account*");
    }

    [Fact]
    public void RowsOfTwoCurrencies_AreRefused()
    {
        var reading = () => _reader.Read($"""
            {FewHeadings}
            14.01.2027,"-41,20",EUR,Mlyn a pekáreň,Odoslané inkaso,SEPA inkaso (platiteľ)
            13.01.2027,"250,00",CZK,Jana Vymyslená,Prijatá platba,Prijatá SEPA platba
            """);

        reading.Should().Throw<FormatException>().WithMessage("*Row 3*in CZK*in EUR*");
    }
}