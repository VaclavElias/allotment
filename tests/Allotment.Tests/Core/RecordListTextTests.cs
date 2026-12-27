namespace Allotment.Tests.Core;

/// <summary>
/// What a list of records says above its rows, and in their place where there are none (D60).
/// </summary>
public class RecordListTextTests
{
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public void TheSums_SayWhatCameInAndWentOut_ForEachCurrency_WithTheTransfersApart()
    {
        RecordSummary[] records =
        [
            Listed(1, -41.20m),
            Listed(2, -6.50m),
            Listed(3, 2400m),
            Listed(4, -300m, RecordExplanation.Transfer),
            Listed(5, -12m, currency: "EUR")
        ];

        RecordListText.Sums(records).Should().Be("12.00 EUR went out; 2,400.00 GBP came in and 47.70 GBP went out; one transfer is not counted");
        RecordListText.Sums([Listed(1, 15m)]).Should().Be("15.00 GBP came in");
        RecordListText.Sums([]).Should().BeEmpty();
    }

    [Fact]
    public void TheLineAboveTheRows_SaysWhatTheListHolds()
    {
        RecordSummary[] records = [Listed(1, -41.20m), Listed(2, -6.50m)];

        RecordListText.Summary(records, RecordsShown.Month, isNarrowed: false, isCutShort: false, unexplained: null).Should().Be("47.70 GBP went out.");
        RecordListText.Summary(records, RecordsShown.All, isNarrowed: false, isCutShort: false, unexplained: null).Should().Be("2 records, of every month.");
        RecordListText.Summary(records, RecordsShown.All, isNarrowed: false, isCutShort: true, unexplained: null).Should().Be("The newest 2 records are shown: search to find an older one.");
        RecordListText.Summary(records, RecordsShown.All, isNarrowed: true, isCutShort: false, unexplained: null).Should().Be("2 records found: 47.70 GBP went out.");
        RecordListText.Summary(records, RecordsShown.Unexplained, isNarrowed: true, isCutShort: true, unexplained: 9).Should().Be("The newest 2 found are shown: 47.70 GBP went out.");
        RecordListText.Summary([records[0]], RecordsShown.Month, isNarrowed: true, isCutShort: false, unexplained: null).Should().Be("One record found: 41.20 GBP went out.");
    }

    [Fact]
    public void OfTheRecordsNotExplained_TheLineSaysHowManyThePoolHas_WhereTheListIsCutShort()
    {
        RecordSummary[] records = [Listed(1, -41.20m), Listed(2, -6.50m)];

        RecordListText.Summary(records, RecordsShown.Unexplained, isNarrowed: false, isCutShort: false, unexplained: 2).Should().Be("2 records are not explained yet.");
        RecordListText.Summary(records, RecordsShown.Unexplained, isNarrowed: false, isCutShort: true, unexplained: 9).Should().Be("9 records are not explained yet: the newest 2 are shown, and the rest follow as these are explained.");
        RecordListText.Summary(records, RecordsShown.Unexplained, isNarrowed: false, isCutShort: true, unexplained: 2).Should().Be("2 records are not explained yet.", "the list holds them all");
        RecordListText.Summary(records, RecordsShown.Unexplained, isNarrowed: false, isCutShort: true, unexplained: null).Should().Be("2 records are not explained yet.", "they are not counted yet");
    }

    [Fact]
    public void AnEmptyList_SaysWhichRecordsThereAreNoneOf()
    {
        RecordListText.Nothing(RecordsShown.Month, RecordDirection.Any, null, _january).Should().Be("No records in January 2027.");
        RecordListText.Nothing(RecordsShown.Month, RecordDirection.In, null, _january).Should().Be("No money came in in January 2027.");
        RecordListText.Nothing(RecordsShown.All, RecordDirection.Any, null, _january).Should().Be("No records yet.");
        RecordListText.Nothing(RecordsShown.All, RecordDirection.Out, null, _january).Should().Be("No money went out yet.");
        RecordListText.Nothing(RecordsShown.Unexplained, RecordDirection.Any, null, _january).Should().Be("Every record is explained.");
        RecordListText.Nothing(RecordsShown.Unexplained, RecordDirection.Out, " ", _january).Should().Be("No money out waits to be explained.");
        RecordListText.Nothing(RecordsShown.Month, RecordDirection.Any, " grocer ", _january).Should().Be("No record in January 2027 has \"grocer\".");
        RecordListText.Nothing(RecordsShown.All, RecordDirection.In, "grocer", _january).Should().Be("No record has \"grocer\" among the money in.");
        RecordListText.Nothing(RecordsShown.Unexplained, RecordDirection.Any, "grocer", _january).Should().Be("No record that is not explained yet has \"grocer\".");
    }

    [Fact]
    public void AnEmptyListOfAPlot_SaysThatNoRecordIsThePlots()
    {
        RecordListText.Nothing(RecordsShown.All, RecordDirection.Any, null, _january, isOfPlot: true).Should().Be("No record is given to the plot or pays a commitment out of it.");
        RecordListText.Nothing(RecordsShown.All, RecordDirection.Any, "date:2027", _january, isOfPlot: true).Should().Be("No record of the plot has \"date:2027\".");
        RecordListText.Nothing(RecordsShown.Unexplained, RecordDirection.Out, null, _january, isOfPlot: true).Should().Be("No record that is not explained yet is given to the plot or pays a commitment out of it among the money out.");
    }

    // A record of a list, with made-up figures.
    private static RecordSummary Listed(int id, decimal amount, RecordExplanation explanation = RecordExplanation.None, string currency = "GBP") => new()
    {
        Id = id,
        BankAccountId = 1,
        BankAccountName = "Current",
        PoolId = 1,
        Currency = currency,
        Date = new DateOnly(2027, 1, 12),
        Description = "A made-up payee",
        Amount = amount,
        Explanation = explanation
    };
}