namespace Allotment.Tests.Services;

/// <summary>
/// What the members of the made-up household are handed, and what an editor's save does to a part that is not
/// the editor's. Each test says, in words and with its figures, one rule that the round over the code put in
/// the place of a fault it found (D66). The whole of what each person is handed is written down under
/// <c>Figures/</c> (<see cref="HouseholdFiguresTests"/>).
/// </summary>
public class HouseholdMembersTests(HouseholdDatabase shared, DatabaseFixture database) : IClassFixture<HouseholdDatabase>, IClassFixture<DatabaseFixture>
{
    private Household Household => shared.Household;

    [Fact]
    public async Task APlotThatIsGivenToFromAPoolAMemberDoesNotSee_IsGivenItInTheMembersMonths_AtTheMembersOwnRates()
    {
        var token = TestContext.Current.CancellationToken;

        var forTheOwner = (await FirstMonthOfTogetherAsync(Household.Owner, token)).Of(Household.Holiday.Id);
        var forTheEditor = (await FirstMonthOfTogetherAsync(Household.Editor, token)).Of(Household.Holiday.Id);
        var forTheViewer = (await FirstMonthOfTogetherAsync(Household.Viewer, token)).Of(Household.Holiday.Id);

        // A quarter of Everyday's 2,000 euros is 500, which is 400 pounds at the owner's rates and at the
        // editor's, who has the same, and 450 at the viewer's own. Beside it are the 50 of Together's own rule.
        forTheOwner.Should().NotBeNull();
        forTheEditor.Should().NotBeNull();
        forTheViewer.Should().NotBeNull();
        (forTheOwner.Received, forTheEditor.Received, forTheViewer.Received).Should().Be((450m, 450m, 500m));
        (forTheEditor.Spent, forTheEditor.Balance).Should().Be((forTheOwner.Spent, forTheOwner.Balance));

        // The owner is handed both ends of it. A member is handed what arrives: neither the pool nor what
        // left it, since a quarter beside what it came to would say what comes in there.
        forTheOwner.Allotments.Should().ContainSingle(allotment => allotment.FromPoolId == Household.Everyday.Id)
            .Which.Should().BeEquivalentTo(new { Taken = 500m, Given = 400m });
        forTheEditor.Allotments.Should().ContainSingle(allotment => allotment.FromPoolId == null)
            .Which.Should().BeEquivalentTo(new { PlotId = Household.Holiday.Id, ToPoolId = Household.Together.Id, Taken = 400m, Given = 400m });
        forTheViewer.Allotments.Should().ContainSingle(allotment => allotment.FromPoolId == null)
            .Which.Should().BeEquivalentTo(new { Taken = 450m, Given = 450m });
    }

    [Fact]
    public async Task WhatAPoolGivesAPlotAMemberDoesNotSee_LeavesThePoolInTheMembersMonths_AndThePlotIsNotHanded()
    {
        var token = TestContext.Current.CancellationToken;

        var forTheOwner = await FirstMonthOfTogetherAsync(Household.Owner, token);
        var forTheEditor = await FirstMonthOfTogetherAsync(Household.Editor, token);
        var forTheViewer = await FirstMonthOfTogetherAsync(Household.Viewer, token);

        // Together gives Car, a plot of Everyday, 25 pounds a month, which are 31.25 euros to the owner.
        forTheOwner.GivenTo(Household.Everyday.Id).Should().Be((25m, 31.25m));
        forTheOwner.Allotments.Should().ContainSingle(allotment => allotment.PlotId == Household.Car.Id);

        // A member's months take it out of the pool too, as money to another pool: what left, and no plot.
        foreach (var forTheMember in new[] { forTheEditor, forTheViewer })
        {
            forTheMember.GivenTo(null).Should().Be((25m, 25m));
            forTheMember.Allotments.Should().NotContain(allotment => allotment.PlotId == Household.Car.Id || allotment.ToPoolId == Household.Everyday.Id);
        }

        // At the same rates the pool is left with the same, whoever looks.
        (forTheEditor.Income, forTheEditor.Allotted, forTheEditor.Remainder).Should().Be((forTheOwner.Income, forTheOwner.Allotted, forTheOwner.Remainder));
    }

    [Fact]
    public async Task APoolThatHasNothingToDoWithTheOneAskedFor_IsNotReadForItsMonths_SoARateItLacksTakesNothingFromThem()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = Household.SignIn(Household.Editor);
        await using var owners = Household.SignIn(Household.Owner);
        var projections = services.GetRequiredService<ProjectionQueries>();

        var months = await projections.GetPoolAsync(Household.Together.Id, 12, Household.January, token);
        var forTheOwner = await owners.GetRequiredService<ProjectionQueries>().GetPoolAsync(Household.Together.Id, 12, Household.January, token);

        // Travel is the editor's own and gives Together nothing: its income in dollars, which has no rate,
        // is no part of these months. They are the owner's, sum for sum.
        months.Should().NotBeNull();
        forTheOwner.Should().NotBeNull();
        months.MissingRate.Should().BeNull();
        months.Months.Should().HaveCount(12);
        months.Months.Select(month => (month.Month, month.Sums.Income, month.Sums.Allotted, month.Sums.Remainder))
            .Should().Equal(forTheOwner.Months.Select(month => (month.Month, month.Sums.Income, month.Sums.Allotted, month.Sums.Remainder)));
        months.OtherPools.Should().BeEmpty("Everyday is not the editor's to see, and Travel has nothing to do with these months");
        forTheOwner.OtherPools.Select(pool => pool.Name).Should().Equal("Everyday");

        // Travel's own months need the rate, and so do all the editor's pools together.
        (await projections.GetPoolAsync(Household.Travel.Id, 12, Household.January, token))!.MissingRate.Should().Be("USD");
        (await projections.GetOverviewAsync(12, Household.January, token)).MissingRate.Should().Be("USD");
    }

    [Fact]
    public async Task ARuleForRecordsThatLeadsToAPlotOfAnotherPool_IsHandedToAMemberAsAnotherPool_WithNoNameAndNoId()
    {
        var token = TestContext.Current.CancellationToken;
        await using var viewers = Household.SignIn(Household.Viewer);
        await using var owners = Household.SignIn(Household.Owner);

        var forViewer = await viewers.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(Household.Together.Id, token);
        var forOwner = await owners.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(Household.Together.Id, token);

        // Car is a plot of Everyday, which the viewer has no access to: the rule says where it leads to nobody but its owner.
        forViewer.Rules.Should().ContainSingle(rule => rule.Contains == "garage").Which.Should().BeEquivalentTo(new { Explanation = RecordExplanation.Plots, Plot = (NamedPlot?)null, IsElsewhere = true, Records = 1 });
        forViewer.Rules.Should().ContainSingle(rule => rule.Contains == "cottage co").Which.Should().BeEquivalentTo(new { Line = new NamedLine(Household.Cottage.Id, "Cottage"), IsElsewhere = false });
        forOwner.Rules.Should().ContainSingle(rule => rule.Contains == "garage").Which.Should().BeEquivalentTo(new { Plot = new NamedPlot(Household.Car.Id, Household.Everyday.Id, "Car", "Everyday", Household.Car.Colour), IsElsewhere = false, Records = 1 });
    }

    [Fact]
    public async Task ARecordGivenToAPlotOfAnotherPool_IsHandedToAMemberWithThePartsTheySee_AndTheRestAsAnotherPool()
    {
        var token = TestContext.Current.CancellationToken;
        await using var viewers = Household.SignIn(Household.Viewer);
        await using var owners = Household.SignIn(Household.Owner);

        var forViewer = await viewers.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(Household.Together.Id, new RecordFilter(), token);
        var forOwner = await owners.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(Household.Together.Id, new RecordFilter(), token);

        // The hardware store is shared by House and by Car of Everyday, and the garage is Car's alone.
        var shared = forViewer.Should().ContainSingle(record => record.Description == "HARDWARE STORE").Subject;
        shared.Shares.Select(share => (share.Plot.Name, share.Plot.PoolName, share.Amount)).Should().Equal(("House", "Together", -22.50m));
        shared.HasPartElsewhere.Should().BeTrue();

        var elsewhere = forViewer.Should().ContainSingle(record => record.Description == "VILLAGE GARAGE").Subject;
        elsewhere.Should().BeEquivalentTo(new { Explanation = RecordExplanation.Plots, HasPartElsewhere = true });
        elsewhere.Shares.Should().BeEmpty();

        // A commitment that goes out of Car too says of Car no more than that it is elsewhere.
        var cottage = forViewer.First(record => record.Description == "COTTAGE CO").Line;
        cottage.Should().NotBeNull();
        cottage.Plots.Select(plot => plot.Name).Should().Equal("House");
        cottage.HasPlotElsewhere.Should().BeTrue();

        forOwner.Should().ContainSingle(record => record.Description == "HARDWARE STORE").Which.Shares.Select(share => (share.Plot.NameIn(Household.Together.Id), share.Amount)).Should().Equal(("Everyday: Car", -22.51m), ("House", -22.50m));
        forOwner.Should().OnlyContain(record => !record.HasPartElsewhere);
    }

    [Fact]
    public async Task AnAllotmentRuleOfAnotherPool_IsHandedToAMemberWithTheEndsTheySee_AndWithItsFormulaOnlyWhereThePoolIsTheirs()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = Household.SignIn(Household.Viewer);

        var rules = await services.GetRequiredService<AllotmentRuleService>().GetPoolRulesAsync(Household.Together.Id, token);

        // Together gives Car, a plot of Everyday: the rule is of a pool the viewer sees, so what it gives by is
        // theirs, and where it leads is no more than "a plot of another pool" (Q43).
        var toCar = rules.Should().ContainSingle(rule => rule.Plot == null).Subject;
        toCar.From.Should().NotBeNull();
        toCar.From.Name.Should().Be("Together");
        toCar.To.Should().BeNull();
        toCar.Formula.Should().Be(new RuleFormula(AllotmentRuleKind.Fixed, new Money(25m, "GBP"), null, Household.January, null));

        // Everyday gives Holiday a quarter of what comes in: of that the viewer is handed what arrives, in the
        // months, and neither the pool nor the quarter, which beside what it came to would say the income (D66).
        var fromEveryday = rules.Should().ContainSingle(rule => rule.From == null).Subject;
        fromEveryday.Formula.Should().BeNull();
        fromEveryday.Plot.Should().NotBeNull();
        (fromEveryday.Plot.Name, fromEveryday.To?.Name).Should().Be(("Holiday", "Together"));
    }

    [Fact]
    public async Task AnEditorsSaveOfARecordsPlots_IsRefused_WhereAPartIsInAPoolTheEditorDoesNotSee_AndTheNoteIsTheirs()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await Household.CreateAsync(database, token);
        var record = household.RecordOf("HARDWARE STORE");
        var deposit = household.RecordOf("FERRY DEPOSIT");
        await using var owners = household.SignIn(household.Owner);
        await using var editors = household.SignIn(household.Editor);
        var explaining = editors.GetRequiredService<ExplainingService>();
        var notTheirs = ChangeResult.Refused(ExplainingService.DivisionIsNotYours);

        (await PartsOfAsync(owners, household, record, token)).Should().Equal(("Car", -22.51m), ("House", -22.50m));

        // The editor is shown House alone, and saves what is shown: how the record is divided is not theirs
        // to change, since the part they do not see would go (D66).
        (await explaining.ExplainAsync([record.Id], ExplanationInput.Plots(new RecordShareInput(household.House.Id)), token)).Should().Be(notTheirs);
        (await explaining.ExplainAsync([record.Id], ExplanationInput.Of(RecordExplanation.Transfer), token)).Should().Be(notTheirs);
        (await explaining.ExplainAsync([record.Id], ExplanationInput.Line(household.Cottage.Id), token)).Should().Be(notTheirs);

        (await PartsOfAsync(owners, household, record, token)).Should().Equal(("Car", -22.51m), ("House", -22.50m));

        // The note is the editor's to write (Q46).
        (await editors.GetRequiredService<RecordService>().SetNoteAsync(record.Id, "Paint and brushes", token)).Should().Be(ChangeResult.Stored);

        // A part that came after the editor's dialog opened is asked too: the stored parts are what counts.
        (await PartsOfAsync(editors, household, deposit, token)).Should().Equal(("Holiday", -20.03m));
        await owners.GetRequiredService<ExplainingService>().ExplainAsync([deposit.Id], ExplanationInput.Plots(new RecordShareInput(household.Holiday.Id), new RecordShareInput(household.Car.Id)), token);

        (await explaining.ExplainAsync([deposit.Id], ExplanationInput.Plots(new RecordShareInput(household.Holiday.Id, 3)), token)).Should().Be(notTheirs);
        (await PartsOfAsync(owners, household, deposit, token)).Should().HaveCount(2);

        // Among several records, the one that is the editor's to divide is changed and the other is counted.
        var garage = household.RecordOf("VILLAGE GARAGE");
        var fromEveryday = household.RecordOf("FROM EVERYDAY");

        (await explaining.ExplainAsync([fromEveryday.Id, garage.Id], ExplanationInput.Plots(new RecordShareInput(household.House.Id)), token)).Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Stored, Changed = 1, Left = 1 });
        (await PartsOfAsync(owners, household, garage, token)).Should().Equal(("Car", -18.40m));
    }

    [Fact]
    public async Task AnEditorsSaveOfALinesParts_IsRefused_WhereAPartIsInAPoolTheEditorDoesNotSee_AndTheNameTheAmountAndTheDaysAreTheirs()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await Household.CreateAsync(database, token);
        var cottage = household.Cottage;
        await using var owners = household.SignIn(household.Owner);
        await using var editors = household.SignIn(household.Editor);
        var lines = editors.GetRequiredService<PlannedLineService>();

        (await PartsOfAsync(owners, household, cottage, token)).Should().Equal(("Car", 1m, 15m), ("House", 1m, 15m));

        // The editor is shown House alone, with its weight.
        var asShown = new PlannedLineInput
        {
            Name = cottage.Name,
            Amount = cottage.Amount,
            Currency = cottage.Currency,
            StartsOn = cottage.StartsOn,
            IntervalMonths = cottage.IntervalMonths,
            Shares = [new PlannedShareInput(household.House.Id)]
        };

        // Another weight would make Car's part 10 where it is 15, and another plot in House's place or beside
        // it would move it too: how the line is divided is not the editor's to change (D66).
        PlannedShareInput[][] otherDivisions =
        [
            [new PlannedShareInput(household.House.Id, 2)],
            [new PlannedShareInput(household.Holiday.Id)],
            [new PlannedShareInput(household.House.Id), new PlannedShareInput(household.Holiday.Id)]
        ];

        foreach (var shares in otherDivisions)
        {
            (await lines.UpdateAsync(cottage.Id, asShown with { Shares = shares }, cottage.Version, token)).Should().Be(ChangeResult.Refused(ExplainingService.DivisionIsNotYours));
        }

        (await PartsOfAsync(owners, household, cottage, token)).Should().Equal(("Car", 1m, 15m), ("House", 1m, 15m));

        // Its name, its amount and its days are the editor's (Q46), with the division as it was shown.
        (await lines.UpdateAsync(cottage.Id, asShown with { Name = "The cottage's rent", Amount = 40m, StartsOn = cottage.StartsOn.AddDays(1) }, cottage.Version, token)).Should().Be(ChangeResult.Stored);

        (await PartsOfAsync(owners, household, cottage, token)).Should().Equal(("Car", 1m, 20m), ("House", 1m, 20m));
        (await PartsOfAsync(editors, household, cottage, token)).Should().Equal(("House", 1m, 20m));

        // The owner, who may change both plots, divides it as they like, over the line as the editor left it.
        var ownerLines = owners.GetRequiredService<PlannedLineService>();
        var asLeft = (await ownerLines.GetPoolLinesAsync(household.Together.Id, token)).Single(line => line.Id == cottage.Id);

        (await ownerLines.UpdateAsync(cottage.Id, asShown with { Shares = [new PlannedShareInput(household.House.Id, 2), new PlannedShareInput(household.Car.Id)] }, asLeft.Version, token)).Should().Be(ChangeResult.Stored);

        (await PartsOfAsync(owners, household, cottage, token)).Should().Equal(("Car", 1m, 10m), ("House", 2m, 20m));
    }

    private async Task<ProjectedPool> FirstMonthOfTogetherAsync(User person, CancellationToken token)
    {
        await using var services = Household.SignIn(person);

        var months = await services.GetRequiredService<ProjectionQueries>().GetPoolAsync(Household.Together.Id, 1, Household.January, token);

        months.Should().NotBeNull();

        return months.Months.Should().ContainSingle().Subject.Sums;
    }

    // A record's parts as the services hand them to somebody, by the plots' names.
    private static async Task<List<(string Plot, decimal Amount)>> PartsOfAsync(ServiceProvider services, Household household, Record record, CancellationToken token)
    {
        var records = await services.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(household.Together.Id, new RecordFilter(), token);

        return [.. records.Single(handed => handed.Id == record.Id).Shares.Select(share => (household.PlotName(share.PlotId), share.Amount))];
    }

    // A line's parts as the services hand them to somebody: the plot, its weight and what it comes to.
    private static async Task<List<(string Plot, decimal Parts, decimal Amount)>> PartsOfAsync(ServiceProvider services, Household household, PlannedLine line, CancellationToken token)
    {
        var lines = await services.GetRequiredService<PlannedLineService>().GetPoolLinesAsync(household.Together.Id, token);

        return [.. lines.Single(handed => handed.Id == line.Id).Parts.Select(part => (household.PlotName(part.PlotId), part.Parts, part.Amount))];
    }
}