using System.Text;
using Allotment.Infrastructure.Statements;

namespace Allotment.Tests.Statements;

public class StatementTextTests
{
    private const string Headings = "Dátum splatnosti,Suma,Mena,Partner,Popis transakcie,Typ transakcie";

    private static readonly Encoding _centralEuropean = CodePagesEncodingProvider.Instance.GetEncoding(1250)!;

    [Fact]
    public void AFileWithNoMark_IsUtf8()
    {
        StatementText.Of(Encoding.UTF8.GetBytes(Headings)).Should().Be(Headings);
    }

    [Fact]
    public void AFileWithAByteOrderMark_IsReadAsItSays_WithoutTheMark()
    {
        foreach (var encoding in new Encoding[] { Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode })
        {
            byte[] file = [.. encoding.GetPreamble(), .. encoding.GetBytes(Headings)];

            StatementText.Of(file).Should().Be(Headings, "the file is {0}", encoding.WebName);
        }
    }

    [Fact]
    public void AFileThatIsNotUtf8_IsReadAsWindows1250()
    {
        StatementText.Of(_centralEuropean.GetBytes(Headings)).Should().Be(Headings);
    }

    [Fact]
    public void AFilesBytes_AreReadByTheReaderTheFileBelongsTo()
    {
        var readers = new StatementReaders([new LloydsStatementReader(), new SlovenskaSporitelnaStatementReader()]);
        var file = _centralEuropean.GetBytes($"{Headings}\n12.01.2027,\"-18,00\",EUR,Vodáreň Dolina a.s.,Trvalý príkaz,SEPA platba trvalým príkazom");

        var statement = readers.Read(file);

        statement.Reader.Should().Be("Slovenská sporiteľňa");
        statement.Rows.Should().ContainSingle().Which.Description.Should().StartWith("Vodáreň Dolina a.s.");
    }

    [Fact]
    public void TheFilesThatAreRead_AreNamedWithTheirBank()
    {
        var readers = new StatementReaders([new LloydsStatementReader(), new SlovenskaSporitelnaStatementReader()]);

        readers.KnownFiles.Should().Equal("Lloyds Bank (Export transactions, as CSV)", "Slovenská sporiteľňa (Export of transactions, as CSV)");
    }
}