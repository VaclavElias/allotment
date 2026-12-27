namespace Allotment.Tests.Core;

/// <summary>
/// The months and the years a drawing or a table can show: what is asked for is brought within them, and the
/// arrows step through them (D60).
/// </summary>
public class PeriodRangeTests
{
    private static readonly Month _now = new(2027, 3);

    // The months of a plan: from this month for two years, with the years from the one the plan started in.
    private static readonly PeriodRange _plan = new(_now, new Month(2029, 2), _now, 2025, 2036);

    // The months of the records: from the first record to this month.
    private static readonly PeriodRange _records = new(new Month(2025, 11), _now, _now);

    [Fact]
    public void WhatIsAskedFor_IsBroughtWithinWhatThereIs()
    {
        _records.Within(Period.Of(new Month(2024, 1))).Should().Be(Period.Of(new Month(2025, 11)));
        _records.Within(Period.Of(new Month(2030, 1))).Should().Be(Period.Of(_now));
        _records.Within(Period.Of(new Month(2026, 6))).Should().Be(Period.Of(new Month(2026, 6)));
        _records.Within(Period.OfYear(2020)).Should().Be(Period.OfYear(2025));
        _records.Within(Period.OfYear(2031)).Should().Be(Period.OfYear(2027));
        _plan.Within(Period.OfYear(2025)).Should().Be(Period.OfYear(2025), "a plan's years reach back to its start, before its months");
        _plan.Within(Period.Of(new Month(2025, 6))).Should().Be(Period.Of(_now));
    }

    [Fact]
    public void TheArrows_StepThroughTheMonthsAndTheYears_AndStopAtTheEnds()
    {
        var first = Period.Of(new Month(2025, 11));

        _records.CanStep(first, -1).Should().BeFalse();
        _records.CanStep(first, 1).Should().BeTrue();
        _records.Step(first, 1).Should().Be(Period.Of(new Month(2025, 12)));
        _records.Step(first, -1).Should().Be(first, "there is no month before the first");
        _records.CanStep(Period.Of(_now), 1).Should().BeFalse();
        _records.CanStep(Period.OfYear(2025), -1).Should().BeFalse();
        _records.CanStep(Period.OfYear(2026), 1).Should().BeTrue();
        _records.CanStep(Period.OfYear(2027), 1).Should().BeFalse();
        _plan.CanStep(Period.OfYear(2035), 1).Should().BeTrue();
        _plan.Step(Period.OfYear(2036), 1).Should().Be(Period.OfYear(2036));
    }

    [Fact]
    public void TheWayBack_LeadsToThisMonthOrThisYear_WhereItCanBeShown()
    {
        _records.CanGoToNow(isYear: false).Should().BeTrue();
        _records.AtNow(isYear: false).Should().Be(Period.Of(_now));
        _records.AtNow(isYear: true).Should().Be(Period.OfYear(2027));
        _records.IsAtNow(Period.Of(_now)).Should().BeTrue();
        _records.IsAtNow(Period.OfYear(2027)).Should().BeTrue();
        _records.IsAtNow(Period.OfYear(2026)).Should().BeFalse();

        var ahead = new PeriodRange(new Month(2027, 6), new Month(2028, 5), _now);

        ahead.CanGoToNow(isYear: false).Should().BeFalse("the months start after this one");
        ahead.CanGoToNow(isYear: true).Should().BeTrue();
    }

    [Fact]
    public void AMonthOfAYear_IsThisMonth_TheLastOfAYearGoneBy_OrTheFirstOfAYearToCome()
    {
        _records.AsMonth(Period.OfYear(2027)).Should().Be(Period.Of(_now));
        _records.AsMonth(Period.OfYear(2026)).Should().Be(Period.Of(new Month(2026, 12)));
        _records.AsMonth(Period.OfYear(2025)).Should().Be(Period.Of(new Month(2025, 12)));
        _records.AsMonth(Period.Of(new Month(2026, 6))).Should().Be(Period.Of(new Month(2026, 6)));
        _plan.AsMonth(Period.OfYear(2028)).Should().Be(Period.Of(new Month(2028, 1)));
        _plan.AsMonth(Period.OfYear(2025)).Should().Be(Period.Of(_now), "a plan's months start from this month");
        _plan.AsMonth(Period.OfYear(2033)).Should().Be(Period.Of(new Month(2029, 2)), "and end where its months do");

        _records.AsYear(Period.Of(new Month(2026, 6))).Should().Be(Period.OfYear(2026));
        _plan.AsYear(Period.OfYear(2040)).Should().Be(Period.OfYear(2036));
    }

    [Fact]
    public void ARangeWhoseLastIsBeforeItsFirst_IsOneMonth()
    {
        var range = new PeriodRange(_now, new Month(2026, 1), _now);

        (range.First, range.Last, range.FirstYear, range.LastYear).Should().Be((_now, _now, 2027, 2027));
    }
}