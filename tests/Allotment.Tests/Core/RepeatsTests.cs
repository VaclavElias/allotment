namespace Allotment.Tests.Core;

public class RepeatsTests
{
    private static readonly DateOnly _today = new(2027, 4, 20);

    [Theory]
    [InlineData("A MADE-UP GYM 12APR27 CD 4821", "A MADE-UP GYM")]
    [InlineData("0001 Vymyslená vodáreň a.s. - Trvalý príkaz - VS 0001", "Vymyslená vodáreň a.s. - Trvalý príkaz - VS")]
    [InlineData("RIVER CAFE, HILL STREET", "RIVER CAFE HILL STREET")]
    [InlineData("4821 1234", "")]
    public void TheWordsOfADescription_AreItsLongestRunWithNoDigit(string description, string words)
    {
        Repeats.WordsOf(description).Should().Be(words);
    }

    [Fact]
    public void AName_IsWrittenAsANameWhereTheBankWroteCapitals_AndLeftAsItIsOtherwise()
    {
        Repeats.NameOf("A MADE-UP GYM").Should().Be("A Made-Up Gym");
        Repeats.NameOf("Vymyslená vodáreň a.s.").Should().Be("Vymyslená vodáreň a.s.");
    }

    [Fact]
    public void RecordsThatShareTheirWordsAMonthApart_AreARepeat_WithTheLastAmountAndTheDayMostCameOn()
    {
        CandidateRecord[] records =
        [
            Row(1, new DateOnly(2027, 1, 12), "A MADE-UP GYM 12JAN27", -40m),
            Row(2, new DateOnly(2027, 2, 12), "A MADE-UP GYM 12FEB27", -40m, plotId: 7),
            Row(3, new DateOnly(2027, 3, 15), "a made-up gym 15MAR27", -40m, plotId: 7),
            Row(4, new DateOnly(2027, 4, 12), "A MADE-UP GYM 12APR27", -42m),
            Row(5, new DateOnly(2027, 3, 3), "CORNER GROCER", -18m),
            Row(6, new DateOnly(2027, 3, 9), "CORNER GROCER", -23m),
            Row(7, new DateOnly(2027, 3, 30), "CORNER GROCER", -9m)
        ];

        var repeat = Repeats.Among(records, [], _today).Should().ContainSingle("a shop of no regular day does not repeat").Which;

        repeat.Should().BeEquivalentTo(new { Kind = PlannedLineKind.Commitment, Words = "A MADE-UP GYM", Name = "A Made-Up Gym", Amount = 42m, Currency = "GBP", IntervalMonths = 1, StartsOn = new DateOnly(2027, 1, 12), PlotId = (int?)7 });
        repeat.Records.Select(record => record.Id).Should().Equal(1, 2, 3, 4);
        repeat.AYear.Should().Be(504m);
    }

    [Fact]
    public void WhatComesEveryThreeMonths_AndMoneyIn_AreFound_AndAMissedPaymentDoesNotHideARepeat()
    {
        CandidateRecord[] records =
        [
            Row(1, new DateOnly(2026, 7, 1), "A MADE-UP INSURER", -90m),
            Row(2, new DateOnly(2026, 10, 1), "A MADE-UP INSURER", -90m),
            Row(3, new DateOnly(2027, 1, 4), "A MADE-UP INSURER", -90m),
            Row(4, new DateOnly(2027, 4, 1), "A MADE-UP INSURER", -90m),
            Row(5, new DateOnly(2026, 12, 2), "A MADE-UP TENANT", 500m, RecordExplanation.Income),
            Row(6, new DateOnly(2027, 1, 2), "A MADE-UP TENANT", 500m, RecordExplanation.Income),
            Row(7, new DateOnly(2027, 3, 2), "A MADE-UP TENANT", 500m, RecordExplanation.Income),
            Row(8, new DateOnly(2027, 4, 2), "A MADE-UP TENANT", 500m, RecordExplanation.Income)
        ];

        var repeats = Repeats.Among(records, [], _today);

        repeats.Select(repeat => (repeat.Kind, repeat.Words, repeat.IntervalMonths)).Should().Equal(
            (PlannedLineKind.Income, "A MADE-UP TENANT", 1),
            (PlannedLineKind.Commitment, "A MADE-UP INSURER", 3));
    }

    [Fact]
    public void OneSupplierWithTwoBills_IsTwoRepeats_ToldApartByTheAmount()
    {
        CandidateRecord[] records =
        [
            Row(1, new DateOnly(2027, 1, 5), "A MADE-UP NETWORK", -32m),
            Row(2, new DateOnly(2027, 1, 5), "A MADE-UP NETWORK", -12m),
            Row(3, new DateOnly(2027, 2, 5), "A MADE-UP NETWORK", -32m),
            Row(4, new DateOnly(2027, 2, 5), "A MADE-UP NETWORK", -12m),
            Row(5, new DateOnly(2027, 3, 5), "A MADE-UP NETWORK", -32m),
            Row(6, new DateOnly(2027, 3, 5), "A MADE-UP NETWORK", -12m)
        ];

        Repeats.Among(records, [], _today).Select(repeat => repeat.Amount).Should().Equal(32m, 12m);
    }

    [Fact]
    public void LeftOut_AreTooFew_WhatStopped_WhatALineLooksLikeAlready_AndWhatPaysALineOrIsATransfer()
    {
        CandidateRecord[] gym =
        [
            Row(1, new DateOnly(2027, 2, 12), "A MADE-UP GYM", -40m),
            Row(2, new DateOnly(2027, 3, 12), "A MADE-UP GYM", -40m),
            Row(3, new DateOnly(2027, 4, 12), "A MADE-UP GYM", -40m)
        ];
        var line = new PlannedLine { Id = 1, Kind = PlannedLineKind.Commitment, Name = "Gym", Amount = 40m, Currency = "GBP", StartsOn = new DateOnly(2027, 4, 10), IntervalMonths = 1 };

        Repeats.Among(gym, [], _today).Should().ContainSingle();
        Repeats.Among(gym[..2], [], _today).Should().BeEmpty("two records are too few");
        Repeats.Among(gym, [], _today.AddMonths(3)).Should().BeEmpty("it stopped: no record for more than two months");
        Repeats.Among(gym, [line], _today).Should().BeEmpty("a line of the amount falls near the last record");
        Repeats.Among([.. gym.Select(record => Row(record.Id, record.Date, record.Description, record.Amount, RecordExplanation.Line))], [], _today).Should().BeEmpty();
        Repeats.Among([.. gym.Select(record => Row(record.Id, record.Date, record.Description, record.Amount, RecordExplanation.Transfer))], [], _today).Should().BeEmpty();
    }

    [Fact]
    public void OneRecord_StartsALineOfEveryMonthFromItsDay_OutOfThePlotItWasGivenTo()
    {
        var plot = new NamedPlot(4, 1, "Books", "Everyday", null);
        var record = new RecordSummary
        {
            Id = 1,
            BankAccountId = 1,
            BankAccountName = "Current",
            PoolId = 1,
            Currency = "GBP",
            Date = new DateOnly(2027, 3, 9),
            Description = "HILL BOOKSHOP 0903",
            Amount = -12.99m,
            Explanation = RecordExplanation.Plots,
            Shares = [new RecordPart(plot, 1m, -12.99m)]
        };

        Repeats.Of(record).Should().BeEquivalentTo(new { Kind = PlannedLineKind.Commitment, Words = "HILL BOOKSHOP", Amount = 12.99m, Currency = "GBP", IntervalMonths = 1, StartsOn = new DateOnly(2027, 3, 9), PlotId = (int?)4 });
        record.CanBePlanned.Should().BeTrue();
        Repeats.CanBePlanned(5m, RecordExplanation.Plots).Should().BeFalse("money that came back into a plot is no income");
    }

    [Fact]
    public void APartGivenToAPoolTheUserDoesNotSee_NamesNoPlotForTheLine()
    {
        var plot = new NamedPlot(4, 1, "Books", "Everyday", null);
        var record = new RecordSummary
        {
            Id = 1,
            BankAccountId = 1,
            BankAccountName = "Current",
            PoolId = 1,
            Currency = "GBP",
            Date = new DateOnly(2027, 3, 9),
            Description = "HILL BOOKSHOP 0903",
            Amount = -12.99m,
            Explanation = RecordExplanation.Plots,
            Shares = [new RecordPart(plot, 1m, -6.50m)],
            HasPartElsewhere = true
        };
        CandidateRecord[] gym =
        [
            Row(1, new DateOnly(2027, 2, 12), "A MADE-UP GYM", -40m, plotId: 7),
            Row(2, new DateOnly(2027, 3, 12), "A MADE-UP GYM", -40m, plotId: 7) with { HasPartElsewhere = true },
            Row(3, new DateOnly(2027, 4, 12), "A MADE-UP GYM", -40m, plotId: 7)
        ];

        // The one plot that is seen is not the whole of where the money went.
        Repeats.Of(record).PlotId.Should().BeNull();
        Repeats.Among(gym, [], _today).Should().ContainSingle().Which.PlotId.Should().BeNull();
    }

    // A record of the one account: money out nobody explained, or given to a plot where one is named.
    private static CandidateRecord Row(int id, DateOnly date, string description, decimal amount, RecordExplanation? explanation = null, int? plotId = null) =>
        new(id, date, description, amount, "GBP", explanation ?? (plotId is null ? RecordExplanation.None : RecordExplanation.Plots))
        {
            PlotIds = plotId is { } plot ? [plot] : []
        };
}