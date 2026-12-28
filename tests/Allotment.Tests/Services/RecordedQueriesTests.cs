namespace Allotment.Tests.Services;

/// <summary>
/// What the records say month by month, through <see cref="RecordedQueries"/>: which records, whose, and the
/// names that go with the sums. The sums themselves are tested without a database, in <c>RecordedTests</c>.
/// </summary>
public class RecordedQueriesTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public async Task TheMonthsAskedFor_AreAddedUp_WithTheNamesOfWhatTheUserSees()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (strangerServices, stranger) = await database.CreateServicesForNewUserAsync(token);
        await using var strangerDisposal = strangerServices;
        var home = await NewHouseholdAsync(user.Id, stranger.Id, token);
        var recordedQueries = services.GetRequiredService<RecordedQueries>();

        var january = (await recordedQueries.GetPoolAsync(home.PoolId, _january, _january, token: token))!;
        var winter = (await recordedQueries.GetPoolAsync(home.PoolId, new Month(2026, 12), new Month(2027, 2), token: token))!;
        var backwards = () => recordedQueries.GetPoolAsync(home.PoolId, new Month(2027, 2), _january, token: token);

        var sums = january.Months.Should().ContainSingle().Which.Sums;
        sums.Incomes.Should().Equal(new ById<decimal>(home.SalaryId, 2400m));
        sums.Plots.Should().BeEquivalentTo([new ById<decimal>(home.FoodId, 20m), new ById<decimal>(home.BillsId, 32m), new ById<decimal>(home.TheirsId, 10m)]);
        sums.Should().BeEquivalentTo(new { UnexplainedOut = 6.50m, Unexplained = 1, Records = 4, TransferredOut = 0m });
        january.Should().BeEquivalentTo(new { Currency = "GBP", First = (Month?)new Month(2026, 12), Last = (Month?)new Month(2027, 2), MissingRate = (string?)null });
        january.ConvertedCurrencies.Should().BeEmpty();
        january.LineNames.Should().Equal(new Dictionary<int, string> { [home.SalaryId] = "Salary" });
        january.Plots.Select(plot => (plot.Id, plot.Name, plot.PoolName)).Should().BeEquivalentTo([(home.FoodId, "Food", "Home"), (home.BillsId, "Bills", "Home")], "a plot of a pool the user does not see is added up and not named");

        winter.Months.Select(month => month.Month).Should().Equal(new Month(2026, 12), _january, new Month(2027, 2));
        winter.Sums.Should().BeEquivalentTo(new { UnexplainedOut = 7.50m, TransferredOut = 300m, Records = 6 });

        await backwards.Should().ThrowAsync<ArgumentException>();
        (await strangerServices.GetRequiredService<RecordedQueries>().GetPoolAsync(home.PoolId, _january, _january, token: token)).Should().BeNull("the pool is not shared with them");
        (await recordedQueries.GetPoolAsync(home.PoolId, new Month(2030, 1), new Month(2030, 12), token: token))!.Months.Should().BeEmpty();
    }

    [Fact]
    public async Task AnAccountInAnotherCurrency_IsConvertedAtTheRatesInUse_AndACurrencyWithNoRateIsNamed()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, user.Id, token);
        var recordedQueries = services.GetRequiredService<RecordedQueries>();
        await services.GetRequiredService<RateService>().SetPlanningRateAsync("GBP", 0.9m, token);

        await using (var context = database.CreateContext())
        {
            var abroad = new BankAccount { PoolId = home.PoolId, Name = "Abroad", Currency = "EUR", StatedOn = new DateOnly(2026, 12, 31), CreatedAt = _now };
            var bread = new Record { BankAccount = abroad, Date = new DateOnly(2027, 3, 4), Description = "A MADE-UP BAKERY", Amount = -10m, Explanation = RecordExplanation.Plots, CreatedAt = _now };
            bread.Shares.Add(new RecordShare { PlotId = home.FoodId });

            context.Add(bread);
            await context.SaveChangesAsync(token);
        }

        var march = (await recordedQueries.GetPoolAsync(home.PoolId, new Month(2027, 3), new Month(2027, 3), token: token))!;
        var inFrancs = (await recordedQueries.GetPoolAsync(home.PoolId, new Month(2027, 3), new Month(2027, 3), "CHF", token))!;

        march.Months.Single().Sums.Plots.Should().Equal(new ById<decimal>(home.FoodId, 9m));
        march.ConvertedCurrencies.Should().Equal("EUR");
        march.Rates.PlannedCurrencies.Should().Contain("GBP");
        inFrancs.Should().BeEquivalentTo(new { Currency = "CHF", MissingRate = "CHF" });
        inFrancs.Months.Should().BeEmpty();
    }

    [Fact]
    public async Task AYearOfThePlan_IsSetBesideTheRecords_MonthByMonth()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (strangerServices, stranger) = await database.CreateServicesForNewUserAsync(token);
        await using var strangerDisposal = strangerServices;
        var home = await NewHouseholdAsync(user.Id, stranger.Id, token);
        var comparisonQueries = services.GetRequiredService<ComparisonQueries>();

        var year = (await comparisonQueries.GetPoolAsync(home.PoolId, 2027, token: token))!;
        var yearBefore = (await comparisonQueries.GetPoolAsync(home.PoolId, 2026, token: token))!;
        var inFrancs = (await comparisonQueries.GetPoolAsync(home.PoolId, 2027, "CHF", token))!;

        year.Months.Select(month => month.Month).Should().Equal(Enumerable.Range(1, 12).Select(number => new Month(2027, number)));
        year.Should().BeEquivalentTo(new { Currency = "GBP", Year = 2027, MissingRate = (string?)null, IsConverted = false });
        year.Pool.Name.Should().Be("Home");
        year.Recorded.First.Should().Be(new Month(2026, 12));

        var january = year.Months[0].Sums;
        january.CameIn.Should().Be(new ComparedAmount(2400m, 2400m));
        january.Incomes.Should().Equal(new ById<ComparedAmount>(home.SalaryId, new ComparedAmount(2400m, 2400m)));
        year.Months[1].Sums.OfIncome(home.SalaryId).Should().Be(new ComparedAmount(2400m, 0m), "the salary was planned and no record is it");
        year.IncomeNames.Should().BeEquivalentTo(new Dictionary<int, string> { [home.SalaryId] = "Salary" });
        january.Plots.Should().BeEquivalentTo([new ById<ComparedAmount>(home.FoodId, new ComparedAmount(0m, 20m)), new ById<ComparedAmount>(home.BillsId, new ComparedAmount(32m, 32m))]);
        january.Elsewhere.Should().Be(10m, "a share in a plot of another pool went out of this one's account");
        january.Unexplained.Should().Be(6.50m);
        january.WentOut.Should().Be(new ComparedAmount(32m, 68.50m));

        var february = year.Months[1].Sums;
        february.Of(home.BillsId).Should().Be(new ComparedAmount(32m, 0m), "the bill was planned and no record paid it");
        february.Moved.Should().Be(-300m);

        yearBefore.Months.Should().OnlyContain(month => month.Sums.CameIn.Planned == null, "the plan starts in January 2027");
        yearBefore.Months[11].Sums.Unexplained.Should().Be(1m);

        // A plot of its own: the bill out of it, line by line, and what was given to it with no commitment.
        var bills = (await comparisonQueries.GetPlotAsync(home.BillsId, 2027, token))!;
        var food = (await comparisonQueries.GetPlotAsync(home.FoodId, 2027, token))!;

        bills.Should().BeEquivalentTo(new { Currency = "GBP", Year = 2027, MissingRate = (string?)null, First = (Month?)_january, Last = (Month?)_january });
        bills.LineNames.Values.Should().Equal("Internet");
        bills.Months[0].Sums.WentOut.Should().Be(new ComparedAmount(32m, 32m));
        bills.Months[0].Sums.Lines.Should().ContainSingle().Which.Amount.Should().Be(new ComparedAmount(32m, 32m));
        bills.Months[1].Sums.WentOut.Should().Be(new ComparedAmount(32m, 0m), "the bill was planned and no record paid it");
        food.Months[0].Sums.Should().BeEquivalentTo(new ComparedPlotSums([], 20m, new ComparedAmount(0m, 20m)), "two thirds of the shop");
        food.Plot.PoolName.Should().Be("Home");
        (await strangerServices.GetRequiredService<ComparisonQueries>().GetPlotAsync(home.BillsId, 2027, token)).Should().BeNull("the plot is not shared with them");

        inFrancs.MissingRate.Should().NotBeNullOrEmpty();
        inFrancs.Months.Should().BeEmpty();
        (await strangerServices.GetRequiredService<ComparisonQueries>().GetPoolAsync(home.PoolId, 2027, token: token)).Should().BeNull("the pool is not shared with them");
    }

    // A pool with two plots, a salary and a bill that goes out of one of them, an account, and six records
    // from December to February; one record is shared with a plot of a pool of somebody else's.
    private async Task<Household> NewHouseholdAsync(int ownerId, int otherOwnerId, CancellationToken token)
    {
        var food = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var bills = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var theirs = new Plot { Name = "Theirs", StartsOn = _january, CreatedAt = _now };
        var salary = new PlannedLine { Kind = PlannedLineKind.Income, Name = "Salary", Amount = 2400m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 25), IntervalMonths = 1, CreatedAt = _now };
        var internet = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Internet", Amount = 32m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 22), IntervalMonths = 1, CreatedAt = _now };
        internet.Shares.Add(new PlannedLineShare { Plot = bills });
        var account = new BankAccount { Name = "Current", Currency = "GBP", StatedOn = new DateOnly(2026, 12, 31), CreatedAt = _now };
        var pool = new Pool { OwnerId = ownerId, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.AddRange([food, bills]);
        pool.Lines.AddRange([salary, internet]);
        pool.BankAccounts.Add(account);
        var elsewhere = new Pool { OwnerId = otherOwnerId, Name = "Elsewhere", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        elsewhere.Plots.Add(theirs);

        var grocer = Row(account, new DateOnly(2027, 1, 12), "CORNER GROCER", -30m, RecordExplanation.Plots);
        grocer.Shares.AddRange([new RecordShare { Plot = food, Parts = 2 }, new RecordShare { Plot = theirs, Parts = 1 }]);
        var paid = Row(account, new DateOnly(2027, 1, 25), "MADE-UP EMPLOYER SALARY", 2400m, RecordExplanation.Line);
        paid.Line = salary;
        var network = Row(account, new DateOnly(2027, 1, 22), "A MADE-UP NETWORK", -32m, RecordExplanation.Line);
        network.Line = internet;

        await using var context = database.CreateContext();

        context.AddRange(pool, elsewhere);
        context.AddRange(
            grocer,
            paid,
            network,
            Row(account, new DateOnly(2027, 1, 31), "RIVER CAFE", -6.50m, RecordExplanation.None),
            Row(account, new DateOnly(2026, 12, 30), "HILL BOOKSHOP", -1m, RecordExplanation.None),
            Row(account, new DateOnly(2027, 2, 1), "ROUND UP 0001", -300m, RecordExplanation.Transfer));
        await context.SaveChangesAsync(token);

        return new Household(pool.Id, food.Id, bills.Id, theirs.Id, salary.Id);
    }

    private static Record Row(BankAccount account, DateOnly date, string description, decimal amount, RecordExplanation explanation) =>
        new() { BankAccount = account, Date = date, Description = description, Amount = amount, Explanation = explanation, CreatedAt = _now };

    private sealed record Household(int PoolId, int FoodId, int BillsId, int TheirsId, int SalaryId);
}