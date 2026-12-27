using Allotment.Domain.Planning;

namespace Allotment.Tests.Services;

/// <summary>
/// What the members of the made-up household are handed, and what an editor's save does to a part that is not
/// the editor's, as it is today. Each test says one fault that the round over the code found, in words and with
/// its figures, and is changed by the step that mends it. The whole of what each person is handed is written
/// down under <c>Figures/</c> (<see cref="HouseholdFiguresTests"/>).
/// </summary>
public class HouseholdMembersTests(HouseholdDatabase shared, DatabaseFixture database) : IClassFixture<HouseholdDatabase>, IClassFixture<DatabaseFixture>
{
    private Household Household => shared.Household;

    [Fact]
    public async Task APlotThatIsGivenToFromAPoolAMemberDoesNotSee_IsGivenNothingOfItInTheMembersMonths()
    {
        var token = TestContext.Current.CancellationToken;

        var forTheOwner = await FirstMonthOfTogetherAsync(Household.Owner, token);
        var forTheViewer = await FirstMonthOfTogetherAsync(Household.Viewer, token);

        // A quarter of Everyday's 2,000 euros is 500, which is 400 pounds to the owner, beside the 50 of Together's own rule.
        forTheOwner.Plots.Single(plot => plot.PlotId == Household.Holiday.Id).Received.Should().Be(450m);
        forTheViewer.Plots.Single(plot => plot.PlotId == Household.Holiday.Id).Received.Should().Be(50m);
    }

    [Fact]
    public async Task WhatAPoolGivesAPlotAMemberDoesNotSee_StaysInThePoolInTheMembersMonths()
    {
        var token = TestContext.Current.CancellationToken;

        var forTheOwner = await FirstMonthOfTogetherAsync(Household.Owner, token);
        var forTheViewer = await FirstMonthOfTogetherAsync(Household.Viewer, token);

        forTheOwner.Allotments.Where(allotment => allotment.PlotId == Household.Car.Id).Sum(allotment => allotment.Taken).Should().Be(25m);
        forTheViewer.Allotments.Should().NotContain(allotment => allotment.PlotId == Household.Car.Id);
    }

    [Fact]
    public async Task APoolThatHasNothingToDoWithTheOneAskedFor_AndNeedsARateNobodySet_LeavesItsOwnerWithoutMonths()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = Household.SignIn(Household.Editor);

        var months = await services.GetRequiredService<ProjectionService>().GetPoolAsync(Household.Together.Id, 12, Household.January, token);

        // Travel is the editor's own and gives Together nothing: its income in dollars is what has no rate.
        months.Should().NotBeNull();
        months.MissingRate.Should().Be("USD");
        months.Months.Should().BeEmpty();
        months.OtherPools.Should().BeEmpty();
    }

    [Fact]
    public async Task ARuleForRecordsThatLeadsToAPlotOfAnotherPool_IsHandedToAMemberWithThatPlotsAndThatPoolsNames()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = Household.SignIn(Household.Viewer);

        var rules = await services.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(Household.Together.Id, token);

        var toCar = rules.Should().ContainSingle(rule => rule.PlotId == Household.Car.Id).Subject;
        toCar.Plot.Should().NotBeNull();
        toCar.Plot.Name.Should().Be("Car");
        toCar.Plot.Pool.Should().NotBeNull();
        toCar.Plot.Pool.Name.Should().Be("Everyday");
    }

    [Fact]
    public async Task AnAllotmentRuleToAPlotOfAnotherPool_IsHandedToAMemberWithoutThePool_AndWithThePlotsName()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = Household.SignIn(Household.Viewer);

        var rules = await services.GetRequiredService<AllotmentRuleService>().GetPoolRulesAsync(Household.Together.Id, token);

        var toCar = rules.Should().ContainSingle(rule => rule.PlotId == Household.Car.Id).Subject;
        toCar.Plot.Should().NotBeNull();
        toCar.Plot.Name.Should().Be("Car");
        toCar.Plot.Pool.Should().BeNull();
    }

    [Fact]
    public async Task AnEditorsSaveOfARecordsPlots_TakesAwayThePartInAPoolTheEditorDoesNotSee()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await Household.CreateAsync(database, token);
        var record = household.RecordOf("HARDWARE STORE");
        await using var owners = household.SignIn(household.Owner);
        await using var editors = household.SignIn(household.Editor);

        (await PartsOfAsync(owners, household, record, token)).Should().Equal(("Car", -22.51m), ("House", -22.50m));

        // The editor is shown House alone, and saves what is shown.
        await editors.GetRequiredService<RecordService>().ExplainAsync([record.Id], ExplanationInput.Plots(new RecordShareInput(household.House.Id)), token);

        (await PartsOfAsync(owners, household, record, token)).Should().Equal(("House", -45.01m));
    }

    [Fact]
    public async Task AnEditorsSaveOfALinesParts_KeepsTheWeightOfThePartNotSeen_AndMovesWhatItComesTo()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await Household.CreateAsync(database, token);
        var cottage = household.Cottage;
        await using var owners = household.SignIn(household.Owner);
        await using var editors = household.SignIn(household.Editor);

        (await PartsOfAsync(owners, household, cottage, token)).Should().Equal(("Car", 1m, 15m), ("House", 1m, 15m));

        var asShown = new PlannedLineInput
        {
            Name = cottage.Name,
            Amount = cottage.Amount,
            Currency = cottage.Currency,
            StartsOn = cottage.StartsOn,
            IntervalMonths = cottage.IntervalMonths,
            Shares = [new PlannedShareInput(household.House.Id, 2)]
        };
        await editors.GetRequiredService<PlannedLineService>().UpdateAsync(cottage.Id, asShown, token);

        // Car's weight is as it was, and Car's part is 10 where it was 15.
        (await PartsOfAsync(owners, household, cottage, token)).Should().Equal(("Car", 1m, 10m), ("House", 2m, 20m));
    }

    private async Task<ProjectedPool> FirstMonthOfTogetherAsync(User person, CancellationToken token)
    {
        await using var services = Household.SignIn(person);

        var months = await services.GetRequiredService<ProjectionService>().GetPoolAsync(Household.Together.Id, 1, Household.January, token);

        months.Should().NotBeNull();

        return months.Months.Should().ContainSingle().Subject.Sums;
    }

    // A record's parts as the services hand them to somebody, by the plots' names.
    private static async Task<List<(string Plot, decimal Amount)>> PartsOfAsync(ServiceProvider services, Household household, Record record, CancellationToken token)
    {
        var records = await services.GetRequiredService<RecordService>().GetPoolRecordsAsync(household.Together.Id, new RecordFilter(), token);

        return [.. records.Single(handed => handed.Id == record.Id).Shares.Select(share => (household.PlotName(share.PlotId), share.Amount))];
    }

    // A line's parts as the services hand them to somebody: the plot, its weight and what it comes to.
    private static async Task<List<(string Plot, decimal Parts, decimal Amount)>> PartsOfAsync(ServiceProvider services, Household household, PlannedLine line, CancellationToken token)
    {
        var lines = await services.GetRequiredService<PlannedLineService>().GetPoolLinesAsync(household.Together.Id, token);

        return [.. lines.Single(handed => handed.Id == line.Id).Shares.Select(share => (household.PlotName(share.PlotId), share.Parts, share.Amount))];
    }
}