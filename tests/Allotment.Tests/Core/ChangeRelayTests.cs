namespace Allotment.Tests.Core;

/// <summary>
/// How <see cref="ChangeRelay"/> tells a user's windows of each other's changes (Q38). No database is needed.
/// </summary>
public class ChangeRelayTests
{
    private const int AnnaId = 1;
    private const int BenId = 2;

    [Fact]
    public void AChangeInOneWindow_IsSaidInTheUsersOtherWindow_AsOneFromElsewhere()
    {
        var relay = new ChangeRelay();
        var here = new Window(relay, AnnaId);
        var there = new Window(relay, AnnaId);

        here.Changes.Notify(new ChangeNotice(new[] { DataChange.Plan, DataChange.Records }, new[] { 7, 8 }));

        here.Heard.Should().ContainSingle().Which.IsFromElsewhere.Should().BeFalse();

        var told = there.Heard.Should().ContainSingle().Subject;
        told.Kinds.Should().BeEquivalentTo(new[] { DataChange.Plan, DataChange.Records });
        told.PoolIds.Should().BeEquivalentTo(new[] { 7, 8 });
        told.MayConcern(7).Should().BeTrue();
        told.MayConcern(9).Should().BeFalse();
        told.IsFromElsewhere.Should().BeTrue();
    }

    [Fact]
    public void TheWindows_TellEachOther_WhicheverChanged()
    {
        var relay = new ChangeRelay();
        var here = new Window(relay, AnnaId);
        var there = new Window(relay, AnnaId);

        here.Changes.Notify(DataChange.Pools);
        there.Changes.Notify(DataChange.Rates);

        here.Heard.Select(notice => (notice.Is(DataChange.Pools), notice.IsFromElsewhere)).Should().Equal((true, false), (false, true));
        there.Heard.Select(notice => (notice.Is(DataChange.Rates), notice.IsFromElsewhere)).Should().Equal((false, true), (true, false));
    }

    [Fact]
    public void AnotherUsersWindow_IsToldNothing()
    {
        var relay = new ChangeRelay();
        var annas = new Window(relay, AnnaId);
        var bens = new Window(relay, BenId);

        annas.Changes.Notify(DataChange.Plan, 3);

        annas.Heard.Should().ContainSingle();
        bens.Heard.Should().BeEmpty();
    }

    // Each window passes on what was changed in it, and never what it was told: with three windows the news
    // would otherwise go round for ever.
    [Fact]
    public void WhatAWindowIsTold_IsNotPassedOnAgain()
    {
        var relay = new ChangeRelay();
        var first = new Window(relay, AnnaId);
        var second = new Window(relay, AnnaId);
        var third = new Window(relay, AnnaId);

        first.Changes.Notify(DataChange.Plots);

        first.Heard.Should().ContainSingle();
        second.Heard.Should().ContainSingle().Which.IsFromElsewhere.Should().BeTrue();
        third.Heard.Should().ContainSingle().Which.IsFromElsewhere.Should().BeTrue();
    }

    [Fact]
    public void AWindowThatLeft_IsToldNothing_AndTellsNothing()
    {
        var relay = new ChangeRelay();
        var staying = new Window(relay, AnnaId);
        var leaving = new Window(relay, AnnaId);

        leaving.Leave();
        leaving.Leave();

        staying.Changes.Notify(DataChange.Pools);
        leaving.Changes.Notify(DataChange.Rates);

        staying.Heard.Should().ContainSingle().Which.Is(DataChange.Pools).Should().BeTrue();
        leaving.Heard.Should().ContainSingle().Which.Is(DataChange.Rates).Should().BeTrue();
    }

    // A window that is alone again after the others left is still told of a window that joins later.
    [Fact]
    public void AWindowThatJoinsLater_IsToldFromThenOn()
    {
        var relay = new ChangeRelay();
        var first = new Window(relay, AnnaId);
        new Window(relay, AnnaId).Leave();

        first.Changes.Notify(DataChange.Pools);
        var later = new Window(relay, AnnaId);
        first.Changes.Notify(DataChange.Rates);

        later.Heard.Should().ContainSingle().Which.Is(DataChange.Rates).Should().BeTrue();
    }

    // The news comes from the code of the window that made the change. The window that is told says where its
    // own components live, and the news is said there and not before.
    [Fact]
    public void TheNews_IsSaidWhereTheWindowLives()
    {
        var relay = new ChangeRelay();
        var here = new Window(relay, AnnaId);
        var there = new Window(relay, AnnaId, isDispatchedLater: true);

        here.Changes.Notify(DataChange.Records, 4);

        there.Heard.Should().BeEmpty();

        there.RunDispatched();

        there.Heard.Should().ContainSingle().Which.IsFromElsewhere.Should().BeTrue();
    }

    [Fact]
    public void AWindowThatLeftWhileTheNewsWasOnItsWay_HearsNothing()
    {
        var relay = new ChangeRelay();
        var here = new Window(relay, AnnaId);
        var there = new Window(relay, AnnaId, isDispatchedLater: true);

        here.Changes.Notify(DataChange.Records, 4);
        there.Leave();
        there.RunDispatched();

        there.Heard.Should().BeEmpty();
    }

    // Windows open and close on other threads than the one a change is said on. This cannot prove the lock, which
    // a run may pass without, but a list changed while it is read fails here sooner or later.
    [Fact]
    public async Task WindowsThatJoinAndLeaveMeanwhile_DoNotDisturbTheTelling()
    {
        const int ChangeCount = 2_000;
        var relay = new ChangeRelay();
        var here = new Window(relay, AnnaId);
        var there = new Window(relay, AnnaId);
        using var isOver = new CancellationTokenSource();

        var comingAndGoing = Enumerable.Range(0, 4)
            .Select(_ => Task.Run(() =>
            {
                while (!isOver.IsCancellationRequested)
                {
                    new Window(relay, AnnaId).Leave();
                    new Window(relay, BenId).Leave();
                }
            }, TestContext.Current.CancellationToken))
            .ToArray();

        for (var change = 0; change < ChangeCount; change++)
        {
            here.Changes.Notify(DataChange.Plan);
        }

        await isOver.CancelAsync();
        await Task.WhenAll(comingAndGoing);

        there.Heard.Should().HaveCount(ChangeCount);
    }

    // A window as the shell joins one: its notifier, what that one said, and a dispatch that runs the work at
    // once or keeps it until the test runs it.
    private sealed class Window
    {
        private readonly Queue<Action> _dispatched = [];
        private readonly IDisposable _membership;

        public Window(ChangeRelay relay, int userId, bool isDispatchedLater = false)
        {
            Changes.Changed += Heard.Add;

            _membership = relay.Join(userId, Changes, work =>
            {
                if (isDispatchedLater)
                {
                    _dispatched.Enqueue(work);
                }
                else
                {
                    work();
                }
            });
        }

        public ChangeNotifier Changes { get; } = new();

        public List<ChangeNotice> Heard { get; } = [];

        public void Leave() => _membership.Dispose();

        public void RunDispatched()
        {
            while (_dispatched.TryDequeue(out var work))
            {
                work();
            }
        }
    }
}