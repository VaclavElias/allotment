namespace Allotment.Tests.Core;

public class ChangeNoticeTests
{
    [Fact]
    public void ANotice_SaysItsKinds_AndThePoolsItTouched()
    {
        var notice = new ChangeNotice([DataChange.Plan, DataChange.Records, DataChange.Plan], [4, 9, 4]);

        notice.Kinds.Should().BeEquivalentTo([DataChange.Plan, DataChange.Records]);
        notice.PoolIds.Should().BeEquivalentTo([4, 9]);
        notice.Is(DataChange.Plan).Should().BeTrue();
        notice.Is(DataChange.Plots).Should().BeFalse();
        notice.IsAny(DataChange.Plots, DataChange.Records).Should().BeTrue();
        notice.IsAny(DataChange.Plots, DataChange.Pools).Should().BeFalse();
        notice.IsAny().Should().BeFalse();
    }

    [Fact]
    public void ANoticeThatNamesPools_ConcernsThose_AndOneThatNamesNone_ConcernsEveryPool()
    {
        var ofTwoPools = ChangeNotice.Of(DataChange.Records, 4, 9);
        var ofAnyPool = ChangeNotice.Of(DataChange.Pools);

        ofTwoPools.MayConcern(4).Should().BeTrue();
        ofTwoPools.MayConcern(9).Should().BeTrue();
        ofTwoPools.MayConcern(5).Should().BeFalse();
        ofAnyPool.PoolIds.Should().BeEmpty();
        ofAnyPool.MayConcern(5).Should().BeTrue("a rename is heard everywhere until a notice can say both ends");
    }

    [Fact]
    public void ANoticeToldToAnotherWindow_SaysTheSame_AsAChangeFromElsewhere()
    {
        var notice = new ChangeNotice([DataChange.Plan, DataChange.Records], [4, 9]);

        var told = notice.FromElsewhere();

        notice.IsFromElsewhere.Should().BeFalse();
        told.IsFromElsewhere.Should().BeTrue();
        told.Kinds.Should().BeEquivalentTo(notice.Kinds);
        told.PoolIds.Should().BeEquivalentTo(notice.PoolIds);
        told.MayConcern(4).Should().BeTrue();
        told.MayConcern(5).Should().BeFalse();
    }

    [Fact]
    public void ANotice_SaysAtLeastOneKind()
    {
        var noKind = () => new ChangeNotice([], [4]);

        noKind.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void TheNotifier_TellsOnceForEachNotice_WithThePoolsItWasGiven()
    {
        var notifier = new ChangeNotifier();
        List<ChangeNotice> heard = [];
        notifier.Changed += heard.Add;

        notifier.Notify(DataChange.Rates);
        notifier.Notify(DataChange.Records, 4);
        notifier.Notify(DataChange.Records, [4, 9, 9]);
        notifier.Notify(new ChangeNotice([DataChange.Plan, DataChange.Records], [9]));
        notifier.Notify([DataChange.Plots, DataChange.Plan], 4, 9);

        heard.Select(notice => (string.Join("+", notice.Kinds.Order()), string.Join(",", notice.PoolIds.Order()))).Should().Equal(
            ("Rates", ""),
            ("Records", "4"),
            ("Records", "4,9"),
            ("Plan+Records", "9"),
            ("Plots+Plan", "4,9"));
    }
}