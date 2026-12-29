namespace Allotment.Tests.Core;

/// <summary>
/// The map of a pool's plan (D60): where each box stands, what is connected to what, what of another pool
/// has a box, and which boxes are marked with the one that is pressed.
/// </summary>
public class PlanMapTests
{
    private const int Salary = 10;
    private const int ChildBenefit = 11;
    private const int Food = 20;
    private const int Bills = 21;
    private const int Holiday = 22;
    private const int Rent = 30;
    private const int Internet = 31;
    private const int Insurance = 32;
    private const int Gym = 33;

    private static readonly Month _january = new(2027, 1);
    private static readonly NamedPool _everyday = new(1, "Everyday", "GBP", Colour.Leaf);
    private static readonly NamedPool _together = new(2, "Together", "EUR", Colour.Pond);
    private static readonly RecordUses _noRecords = new(new Dictionary<int, int>(), new Dictionary<int, int>(), new Dictionary<int, int>(), new Dictionary<int, int>());

    private static readonly PoolSummary _pool = new()
    {
        Id = 1,
        Name = "Everyday",
        Currency = "GBP",
        Colour = Colour.Leaf,
        StartsOn = _january,
        Role = PoolRole.Owner,
        Plots = [Plot(Food, "Food", Colour.Rose), Plot(Bills, "Bills", Colour.Sky), Plot(Holiday, "Holiday", null)]
    };

    private static readonly LineSummary[] _lines =
    [
        Line(Salary, PlannedLineKind.Income, "Salary", 2400m),
        Line(ChildBenefit, PlannedLineKind.Income, "Child benefit", 100m),
        Line(Rent, PlannedLineKind.Commitment, "Rent", 900m, Bills),
        Line(Internet, PlannedLineKind.Commitment, "Internet", 30m, Bills),
        Line(Insurance, PlannedLineKind.Commitment, "Insurance", 60m, Holiday, Bills),
        Line(Gym, PlannedLineKind.Commitment, "Gym", 25m)
    ];

    private static readonly RuleSummary[] _rules =
    [
        Rule(1, _everyday, Bills, new RuleFormula(AllotmentRuleKind.Needs, null, null, _january, null)),
        Rule(2, _everyday, Food, new RuleFormula(AllotmentRuleKind.Fixed, new Money(300m, "GBP"), null, _january, null)),
        Rule(3, _everyday, Holiday, new RuleFormula(AllotmentRuleKind.Percentage, null, 5m, _january, null)),
        Rule(4, _together, Holiday, null)
    ];

    [Fact]
    public void WhatIsWrong_IsSaidOnItsBox_AndABoxWithNothingWrongSaysNothing()
    {
        var concerns = new MapConcerns(new Dictionary<int, Month> { [Food] = _january.AddMonths(2) }, new Dictionary<int, Month> { [Internet] = _january });
        var rules = _rules.Where(rule => rule.Plot?.Id != Holiday).ToArray();

        var boxes = PlanMap.Of(_pool, _lines, rules, _noRecords, concerns).Boxes.ToDictionary(box => box.Key);

        (boxes["plot-20"].Concern, boxes["plot-20"].IsSerious).Should().Be(("Below nothing in Mar 2027", true));
        (boxes["plot-22"].Concern, boxes["plot-22"].IsSerious).Should().Be(("No allotment", false));
        (boxes["line-31"].Concern, boxes["line-31"].IsSerious).Should().Be(("Over its plan in Jan 2027", false));
        boxes["plot-22"].Text.Should().Be("No allotment", "it is said once");
        boxes["line-31"].Text.Should().StartWith("Over its plan in Jan 2027 · ");
        boxes.Values.Where(box => box.Concern is not null).Select(box => box.Key).Should().BeEquivalentTo("plot-20", "plot-22", "line-31");
        PlanMap.Of(_pool, _lines, _rules, _noRecords).Boxes.Should().OnlyContain(box => box.Concern == null);
    }

    [Fact]
    public void EachBox_StandsInItsColumn_APlotInTheMiddleOfItsCommitments_AndThePoolInTheMiddleOfItsIncomes()
    {
        var map = PlanMap.Of(_pool, _lines, _rules, _noRecords);

        map.Boxes.Select(box => (box.Key, box.Column, box.Row)).Should().BeEquivalentTo(new[]
        {
            ("line-10", MapColumn.Income, 0d),
            ("line-11", MapColumn.Income, 1d),
            ("pool-1", MapColumn.Pool, 0.5d),
            ("pool-2", MapColumn.Pool, 1.5d),
            ("plot-21", MapColumn.Plot, 1d),
            ("plot-20", MapColumn.Plot, 3d),
            ("plot-22", MapColumn.Plot, 4d),
            ("line-30", MapColumn.Commitment, 0d),
            ("line-31", MapColumn.Commitment, 1d),
            ("line-32", MapColumn.Commitment, 2d),
            ("line-33", MapColumn.Commitment, 5d)
        });
        map.Rows.Should().Be(6d);
    }

    [Fact]
    public void ABox_SaysWhatItIs_InAFewWords_AndWhereItLeads()
    {
        var uses = new RecordUses(new Dictionary<int, int> { [Rent] = 12 }, new Dictionary<int, int> { [Food] = 40 }, new Dictionary<int, int> { [Rent] = 1 }, new Dictionary<int, int> { [Food] = 2 });
        var boxes = PlanMap.Of(_pool, _lines, _rules, uses).Boxes.ToDictionary(box => box.Key);

        boxes["pool-1"].Should().Be(new MapBox("pool-1", "Everyday", "3 allotments", MapColumn.Pool, 0.5d, Colour.Leaf, Destination.ToPool(1, PoolTab.Allotments)));
        boxes["pool-2"].Should().Be(new MapBox("pool-2", "Together", "Gives to one plot here", MapColumn.Pool, 1.5d, Colour.Pond, Destination.ToPool(2, PoolTab.Map)));
        boxes["line-10"].Should().Be(new MapBox("line-10", "Salary", "2,400.00 GBP", MapColumn.Income, 0d, LeadsTo: Destination.ToPool(1, PoolTab.Lines)));
        boxes["plot-20"].Should().Be(new MapBox("plot-20", "Food", "300.00 GBP a month", MapColumn.Plot, 3d, Colour.Rose, Destination.ToPlot(Food))
        {
            Records = "40 records",
            RecordsLeadTo = Destination.To(new PoolAddress(1, PoolTab.Records) { PlotId = Food }),
            RecordRules = "2 rules"
        });
        boxes["plot-20"].Text.Should().Be("300.00 GBP a month \u00B7 40 records \u00B7 2 rules");
        boxes["plot-20"].RecordsLeadTo?.Pool?.ToString().Should().Be("pools/1?tab=records&plot=20");
        boxes["plot-21"].Note.Should().Be("What it needs");
        boxes["plot-22"].Note.Should().Be("2 allotments", "its own pool's and another pool's");
        boxes["line-30"].Should().Be(new MapBox("line-30", "Rent", "900.00 GBP", MapColumn.Commitment, 0d, LeadsTo: Destination.ToPool(1, PoolTab.Lines)) { Records = "12 records", RecordsLeadTo = Destination.To(new PoolAddress(1, PoolTab.Records) { LineId = 30 }), RecordRules = "one rule" });
        boxes["line-33"].Note.Should().Be("25.00 GBP, out of no plot");
    }

    [Fact]
    public void TheLines_RunFromAnIncomeToThePool_FromAPoolToThePlotsItGivesTo_AndFromAPlotToItsCommitments()
    {
        var map = PlanMap.Of(_pool, _lines, _rules, _noRecords);

        map.Links.Should().BeEquivalentTo(new[]
        {
            new MapLink("line-10", "pool-1", Colour.Leaf),
            new MapLink("line-11", "pool-1", Colour.Leaf),
            new MapLink("pool-1", "plot-21", Colour.Sky),
            new MapLink("pool-1", "plot-20", Colour.Rose),
            new MapLink("pool-1", "plot-22", null),
            new MapLink("pool-2", "plot-22", null),
            new MapLink("plot-21", "line-30", Colour.Sky),
            new MapLink("plot-21", "line-31", Colour.Sky),
            new MapLink("plot-21", "line-32", Colour.Sky),
            new MapLink("plot-22", "line-32", null)
        });
    }

    [Fact]
    public void APoolWithNoPlan_IsOneBox()
    {
        var map = PlanMap.Of(_pool with { Plots = [] }, [], [], _noRecords);

        map.Boxes.Should().Equal(new MapBox("pool-1", "Everyday", "No allotments yet", MapColumn.Pool, 0d, Colour.Leaf, Destination.ToPool(1, PoolTab.Allotments)));
        map.Links.Should().BeEmpty();
        map.Rows.Should().Be(1d);
    }

    [Fact]
    public void WhatBelongsToAPoolTheUserDoesNotSee_IsOneBoxWithNoName_WhichLeadsNowhere()
    {
        RuleSummary[] rules =
        [
            Rule(1, _everyday, Food, new RuleFormula(AllotmentRuleKind.Needs, null, null, _january, null)),
            new() { Id = 5, From = _everyday, Formula = new RuleFormula(AllotmentRuleKind.Percentage, null, 5m, _january, null) },
            new() { Id = 6, Plot = _pool.Plots[0].Named },
            new() { Id = 7, Plot = _pool.Plots[1].Named }
        ];
        LineSummary[] lines =
        [
            Line(Rent, PlannedLineKind.Commitment, "Rent", 900m, Bills),
            Line(40, PlannedLineKind.Commitment, "Car", 80m) with { HasPartElsewhere = true },
            Line(41, PlannedLineKind.Commitment, "Boiler", 15m, Bills) with { Pool = null }
        ];

        var map = PlanMap.Of(_pool, lines, rules, _noRecords);
        var boxes = map.Boxes.ToDictionary(box => box.Key);

        boxes["plot-"].Should().Be(new MapBox("plot-", "A plot of another pool", "5% of income", MapColumn.Plot, 4d));
        boxes["pool-"].Should().Be(new MapBox("pool-", "Another pool", "Gives to 2 plots here", MapColumn.Pool, 1d));
        boxes["line-40"].Note.Should().Be("80.00 GBP, out of a plot of another pool");
        boxes["line-41"].Should().Be(new MapBox("line-41", "Another pool: Boiler", "15.00 GBP", MapColumn.Commitment, 1d));
        map.Links.Should().Contain(new[] { new MapLink("pool-1", "plot-", null), new MapLink("pool-", "plot-20", Colour.Rose), new MapLink("pool-", "plot-21", Colour.Sky) });
    }

    [Fact]
    public void WhatThePlanHasOfAnotherPoolTheUserSees_StandsUnderThatPoolsName_AndLeadsThere()
    {
        var trips = new NamedPlot(50, 2, "Trips", "Together", Colour.River);
        RuleSummary[] rules = [new() { Id = 8, From = _everyday, Plot = trips, To = _together, Formula = new RuleFormula(AllotmentRuleKind.Target, null, null, _january, null) }];
        LineSummary[] lines = [Line(42, PlannedLineKind.Commitment, "Car", 80m, Food) with { Pool = _together }];

        var boxes = PlanMap.Of(_pool, lines, rules, _noRecords).Boxes.ToDictionary(box => box.Key);

        boxes["plot-50"].Should().Be(new MapBox("plot-50", "Together: Trips", "To its target", MapColumn.Plot, 3d, Colour.River, Destination.ToPlot(50)));
        boxes["line-42"].Should().Be(new MapBox("line-42", "Together: Car", "80.00 GBP", MapColumn.Commitment, 1d, LeadsTo: Destination.ToPool(2, PoolTab.Lines)));
    }

    [Fact]
    public void ABoxThatIsPressed_MarksWhatLeadsToIt_AndWhatItLeadsTo()
    {
        var map = PlanMap.Of(_pool, _lines, _rules, _noRecords);

        var holiday = Picked(map, "plot-22");

        holiday.Key.Should().Be("plot-22");
        holiday.BoxesBefore.Should().BeEquivalentTo("plot-22", "pool-1", "pool-2", "line-10", "line-11");
        holiday.BoxesAfter.Should().BeEquivalentTo("plot-22", "line-32");
        holiday.Holds("line-32").Should().BeTrue();
        holiday.Holds("plot-21").Should().BeFalse("the insurance's other plot is neither before the holidays nor after them");
        holiday.Holds(new MapLink("pool-2", "plot-22", null)).Should().BeTrue();
        holiday.Holds(new MapLink("plot-22", "line-32", null)).Should().BeTrue();
        holiday.Holds(new MapLink("plot-21", "line-32", Colour.Sky)).Should().BeFalse("only one end of it is marked");
        holiday.Holds(new MapLink("pool-1", "plot-21", Colour.Sky)).Should().BeFalse();

        var salary = Picked(map, "line-10");

        salary.BoxesBefore.Should().BeEquivalentTo("line-10");
        salary.BoxesAfter.Should().BeEquivalentTo("line-10", "pool-1", "plot-20", "plot-21", "plot-22", "line-30", "line-31", "line-32");
    }

    [Fact]
    public void AfterAChange_ABoxStaysPressedWhereTheMapStillHasIt_AndNothingIsPressedWhereItIsGone()
    {
        var before = Picked(PlanMap.Of(_pool, _lines, _rules, _noRecords), "plot-22");
        var withoutInsurance = PlanMap.Of(_pool, [.. _lines.Where(line => line.Id != Insurance)], _rules, _noRecords);
        var withoutHoliday = PlanMap.Of(_pool with { Plots = [.. _pool.Plots.Where(plot => plot.Id != Holiday)] }, [.. _lines.Where(line => line.Id != Insurance)], [.. _rules.Where(rule => rule.Plot?.Id != Holiday)], _noRecords);

        before.BoxesAfter.Should().Contain("line-32");
        Picked(withoutInsurance, before.Key).BoxesAfter.Should().ContainSingle("what is marked is worked out from the map as it is now").Which.Should().Be("plot-22");
        withoutHoliday.Pick(before.Key).Should().BeNull();
        withoutHoliday.Pick(null).Should().BeNull();
        withoutHoliday.Pick("nothing").Should().BeNull();
    }

    [Fact]
    public void TheKeys_SayWhatABoxIsOf()
    {
        PlanMap.PoolKey(1).Should().Be("pool-1");
        PlanMap.PoolKey(null).Should().Be("pool-");
        PlanMap.PlotKey(20).Should().Be("plot-20");
        PlanMap.PlotKey(null).Should().Be("plot-");
        PlanMap.LineKey(30).Should().Be("line-30");
    }

    // The box that is pressed, which the test says the map has.
    private static MapPick Picked(PlanMap map, string key) => map.Pick(key) ?? throw new InvalidOperationException($"The map has no box \"{key}\".");

    private static PlotSummary Plot(int id, string name, Colour? colour) => new() { Id = id, PoolId = 1, Name = name, Colour = colour, StartsOn = _january, PoolName = "Everyday", Currency = "GBP" };

    // A line of the pool, a commitment in equal parts out of the plots named.
    private static LineSummary Line(int id, PlannedLineKind kind, string name, decimal amount, params int[] plotIds) => new()
    {
        Id = id,
        Pool = _everyday,
        Kind = kind,
        Name = name,
        Amount = new Money(amount, "GBP"),
        Schedule = Schedule.Monthly(new DateOnly(2027, 1, 5)),
        Parts = [.. plotIds.Select(plotId => new PlotPart(Named(plotId), 1m, amount / plotIds.Length))],
        Version = []
    };

    // A rule that gives to a plot of the pool.
    private static RuleSummary Rule(int id, NamedPool from, int plotId, RuleFormula? formula) => new() { Id = id, From = from, Plot = Named(plotId), To = _everyday, Formula = formula };

    private static NamedPlot Named(int plotId) => plotId switch
    {
        Food => new NamedPlot(Food, 1, "Food", "Everyday", Colour.Rose),
        Bills => new NamedPlot(Bills, 1, "Bills", "Everyday", Colour.Sky),
        _ => new NamedPlot(Holiday, 1, "Holiday", "Everyday", null)
    };
}