using Allotment.Domain.Records;

namespace Allotment.Tests.Domain;

public class LineOffersTests
{
    private static readonly DateOnly _march = new(2027, 3, 18);

    [Theory]
    [InlineData(-32.00, true, true)]
    [InlineData(-33.50, true, false)]
    [InlineData(-28.80, true, false)]
    [InlineData(-35.21, false, false)]
    [InlineData(-28.79, false, false)]
    [InlineData(32.00, false, false)]
    public void ARecord_IsOfferedTheLineOfItsAmount_SureWhenTheSame_AndLikelyWithinATenth(double amount, bool isOffered, bool isSure)
    {
        var internet = Commitment(1, "Internet", 32m, new DateOnly(2027, 1, 22));

        var offer = LineOffers.For(_march, (decimal)amount, "GBP", [internet]);

        (offer is not null).Should().Be(isOffered);
        (offer?.IsSure ?? false).Should().Be(isSure);
    }

    [Fact]
    public void MoneyIn_IsOfferedAnIncome_AndOnlyALineOfTheAccountsCurrency()
    {
        var salary = new PlannedLine { Id = 1, Kind = PlannedLineKind.Income, Name = "Salary", Amount = 2400m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 25), IntervalMonths = 1 };
        var rent = Commitment(2, "Rent", 2400m, new DateOnly(2027, 1, 25));

        LineOffers.For(_march, 2400m, "GBP", [rent, salary])!.Line.Should().BeSameAs(salary);
        LineOffers.For(_march, -2400m, "GBP", [rent, salary])!.Line.Should().BeSameAs(rent);
        LineOffers.For(_march, 2400m, "EUR", [rent, salary]).Should().BeNull("an amount in euros is not the same amount in pounds");
    }

    [Fact]
    public void ALineOfEveryMonth_IsNearOnAnyDay_AndOneOfEveryYearOnlyAroundItsDay()
    {
        var monthly = Commitment(1, "Internet", 32m, new DateOnly(2027, 1, 22));
        var yearly = Commitment(2, "Insurance", 150m, new DateOnly(2027, 6, 10), interval: 12);
        var once = Commitment(3, "Roof", 900m, new DateOnly(2027, 6, 10), interval: 0);

        LineOffers.For(new DateOnly(2027, 3, 1), -32m, "GBP", [monthly]).Should().NotBeNull();
        LineOffers.For(new DateOnly(2027, 6, 26), -150m, "GBP", [yearly]).Should().NotBeNull("16 days after its day");
        LineOffers.For(new DateOnly(2027, 6, 27), -150m, "GBP", [yearly]).Should().BeNull("17 days after its day");
        LineOffers.For(new DateOnly(2028, 6, 1), -150m, "GBP", [yearly]).Should().NotBeNull("its day of the year after");
        LineOffers.For(new DateOnly(2027, 5, 28), -900m, "GBP", [once]).Should().NotBeNull();
        LineOffers.For(new DateOnly(2028, 6, 10), -900m, "GBP", [once]).Should().BeNull("once is once");
    }

    [Fact]
    public void ALine_IsOfferedToTheMonthsBeforeItStarts_AndNotToThoseAfterItEnded()
    {
        var internet = Commitment(1, "Internet", 32m, new DateOnly(2027, 1, 22));
        var ended = Commitment(2, "Gym", 25m, new DateOnly(2026, 1, 5), endsOn: new DateOnly(2026, 6, 30));

        LineOffers.For(new DateOnly(2026, 4, 3), -32m, "GBP", [internet])!.IsSure.Should().BeTrue("a statement goes back further than the plan");
        LineOffers.For(new DateOnly(2026, 6, 7), -25m, "GBP", [ended]).Should().NotBeNull();
        LineOffers.For(new DateOnly(2026, 9, 5), -25m, "GBP", [ended]).Should().BeNull();
    }

    [Fact]
    public void TwoLinesOfOneAmount_AreNotToldApartOnOneDay_AndTheNearerDayIsOnlyLikely()
    {
        var water = Commitment(1, "Water", 30m, new DateOnly(2027, 1, 22));
        var electricity = Commitment(2, "Electricity", 30m, new DateOnly(2027, 1, 22));
        var gym = Commitment(3, "Gym", 30m, new DateOnly(2027, 1, 5));

        LineOffers.For(new DateOnly(2027, 3, 10), -30m, "GBP", [water, electricity]).Should().BeNull();

        var offer = LineOffers.For(new DateOnly(2027, 3, 7), -30m, "GBP", [water, gym])!;

        offer.Line.Should().BeSameAs(gym);
        offer.IsSure.Should().BeFalse();
    }

    [Fact]
    public void TheLineThatFallsOnADay_CountsBeforeTheOneThatWouldHave_AndTheNearerAmountBeforeBoth()
    {
        var before = Commitment(1, "Internet", 30m, new DateOnly(2026, 1, 22), endsOn: new DateOnly(2026, 11, 30));
        var after = Commitment(2, "Internet", 30m, new DateOnly(2026, 12, 22));
        var dearer = Commitment(3, "Water", 31m, new DateOnly(2026, 1, 22));

        var offer = LineOffers.For(new DateOnly(2026, 6, 20), -30m, "GBP", [after, before])!;

        offer.Line.Should().BeSameAs(before);
        offer.IsSure.Should().BeTrue();
        LineOffers.For(new DateOnly(2026, 6, 20), -31m, "GBP", [after, before, dearer])!.Line.Should().BeSameAs(dearer);
    }

    [Fact]
    public void AmongRecords_OnlyThoseNobodyExplainedAreOffered_AndTwoOfAMonthForOneLineAreNotSure()
    {
        var account = new Account { Name = "Current", Currency = "GBP" };
        var internet = Commitment(1, "Internet", 32m, new DateOnly(2027, 1, 22));
        var salary = new PlannedLine { Id = 2, Kind = PlannedLineKind.Income, Name = "Salary", Amount = 2400m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 25), IntervalMonths = 1 };

        var january = Out(1, new DateOnly(2027, 1, 20), -32m, account);
        var februaryBill = Out(2, new DateOnly(2027, 2, 20), -32m, account);
        var februaryShop = Out(3, new DateOnly(2027, 2, 9), -32m, account);
        var explained = Out(4, new DateOnly(2027, 3, 20), -32m, account);
        explained.Explanation = RecordExplanation.Transfer;
        var pay = new Record { Id = 5, Date = new DateOnly(2027, 1, 25), Description = "A MADE-UP EMPLOYER", Amount = 2400m, Explanation = RecordExplanation.Income, Account = account };
        var withNoAccount = Out(6, new DateOnly(2027, 4, 20), -32m, null);

        var offers = LineOffers.Among([january, februaryBill, februaryShop, explained, pay, withNoAccount], [internet, salary]);

        offers.Select(found => (found.Record.Id, found.Offer.Line.Id, found.Offer.IsSure)).Should().Equal((1, 1, true), (2, 1, false), (3, 1, false), (5, 2, true));
    }

    private static PlannedLine Commitment(int id, string name, decimal amount, DateOnly startsOn, int interval = 1, DateOnly? endsOn = null) =>
        new() { Id = id, Kind = PlannedLineKind.Commitment, Name = name, Amount = amount, Currency = "GBP", StartsOn = startsOn, IntervalMonths = interval, EndsOn = endsOn };

    private static Record Out(int id, DateOnly date, decimal amount, Account? account) =>
        new() { Id = id, Date = date, Description = "A MADE-UP SHOP", Amount = amount, Account = account };
}