namespace Allotment.Tests.Core;

/// <summary>
/// The making of planned lines out of what repeats: which repeat a line is made of, and when the list of
/// what repeats comes back.
/// </summary>
public class RepeatPlanningTests
{
    [Fact]
    public void ARecordThatIsOneOfSeveralThatRepeat_IsPlannedWithThemAll()
    {
        var planning = new RepeatPlanning();
        var repeat = Repeating(1, 2, 3);
        planning.Take(new[] { Repeating(7, 8, 9), repeat });

        planning.Plan(Listed(2));

        planning.Planned.Should().BeSameAs(repeat);
        planning.IsListShown.Should().BeFalse();
    }

    [Fact]
    public void ARecordThatRepeatsNowhere_IsPlannedAlone()
    {
        var planning = new RepeatPlanning();
        planning.Take(new[] { Repeating(1, 2, 3) });

        planning.Plan(Listed(5));

        planning.Planned.Should().NotBeNull();
        planning.Planned.Records.Should().ContainSingle().Which.Id.Should().Be(5);
    }

    [Fact]
    public void ARepeatPickedInTheList_BringsTheListBack_WhenItIsPlannedOrGivenUp()
    {
        var planning = new RepeatPlanning();
        var repeat = Repeating(1, 2, 3);
        planning.Take(new[] { repeat });

        planning.ShowList();
        planning.HideList();
        planning.PlanFromList(repeat);
        planning.Stop();

        planning.Planned.Should().BeNull();
        planning.IsListShown.Should().BeTrue();
    }

    [Fact]
    public void TheListStaysAway_WhereNothingRepeatsAnyMore_OrTheRepeatWasNotPickedInIt()
    {
        var planning = new RepeatPlanning();
        var repeat = Repeating(1, 2, 3);
        planning.Take(new[] { repeat });

        planning.PlanFromList(repeat);
        planning.Take(Array.Empty<Repeat>());
        planning.Stop();

        planning.IsListShown.Should().BeFalse();

        planning.Take(new[] { repeat });
        planning.Plan(Listed(2));
        planning.Stop();

        planning.Planned.Should().BeNull();
        planning.IsListShown.Should().BeFalse();
    }

    [Fact]
    public void ARepeatPickedInTheList_AndThenARecordOfARow_DoesNotBringTheListBack()
    {
        var planning = new RepeatPlanning();
        var repeat = Repeating(1, 2, 3);
        planning.Take(new[] { repeat });

        planning.PlanFromList(repeat);
        planning.Stop();
        planning.HideList();
        planning.Plan(Listed(2));
        planning.Stop();

        planning.IsListShown.Should().BeFalse();
    }

    // Something that repeats every month, seen with the records of these ids, with made-up figures.
    private static Repeat Repeating(params int[] recordIds) => new(
        PlannedLineKind.Commitment,
        "HILL BOOKSHOP",
        12.99m,
        "GBP",
        1,
        new DateOnly(2027, 1, 9),
        [.. recordIds.Select((id, index) => new RepeatedRecord(id, new DateOnly(2027, 1 + index, 9), -12.99m, RecordExplanation.None))],
        null);

    // A record of a list, with made-up figures.
    private static RecordSummary Listed(int id) => new()
    {
        Id = id,
        BankAccountId = 1,
        BankAccountName = "Current",
        PoolId = 1,
        Currency = "GBP",
        Date = new DateOnly(2027, 2, 9),
        Description = "HILL BOOKSHOP 0902",
        Amount = -12.99m,
        Explanation = RecordExplanation.None
    };
}