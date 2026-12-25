using Allotment.Domain.Records;

namespace Allotment.Tests.Services;

/// <summary>
/// What the records say month by month, through <see cref="RecordedService"/>: which records, whose, and the
/// names that go with the sums. The sums themselves are tested without a database, in <c>RecordedTests</c>.
/// </summary>
public class RecordedServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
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
        var recordedService = services.GetRequiredService<RecordedService>();

        var january = (await recordedService.GetPoolAsync(home.PoolId, _january, _january, token: token))!;
        var winter = (await recordedService.GetPoolAsync(home.PoolId, new Month(2026, 12), new Month(2027, 2), token: token))!;
        var backwards = () => recordedService.GetPoolAsync(home.PoolId, new Month(2027, 2), _january, token: token);

        var sums = january.Months.Should().ContainSingle().Which.Sums;
        sums.Incomes.Should().Equal(new RecordedAmount(home.SalaryId, 2400m));
        sums.Plots.Should().BeEquivalentTo([new RecordedAmount(home.FoodId, 20m), new RecordedAmount(home.BillsId, 32m), new RecordedAmount(home.TheirsId, 10m)]);
        sums.Should().BeEquivalentTo(new { UnexplainedOut = 6.50m, Unexplained = 1, Records = 4, TransferredOut = 0m });
        january.Should().BeEquivalentTo(new { Currency = "GBP", First = (Month?)new Month(2026, 12), Last = (Month?)new Month(2027, 2), MissingRate = (string?)null });
        january.ConvertedFrom.Should().BeEmpty();
        january.LineNames.Should().Equal(new Dictionary<int, string> { [home.SalaryId] = "Salary" });
        january.Plots.Select(plot => (plot.Id, plot.Name, plot.Pool!.Name)).Should().BeEquivalentTo([(home.FoodId, "Food", "Home"), (home.BillsId, "Bills", "Home")], "a plot of a pool the user does not see is added up and not named");

        winter.Months.Select(month => month.Month).Should().Equal(new Month(2026, 12), _january, new Month(2027, 2));
        winter.Sums.Should().BeEquivalentTo(new { UnexplainedOut = 7.50m, TransferredOut = 300m, Records = 6 });

        await backwards.Should().ThrowAsync<ArgumentException>();
        (await strangerServices.GetRequiredService<RecordedService>().GetPoolAsync(home.PoolId, _january, _january, token: token)).Should().BeNull("the pool is not shared with them");
        (await recordedService.GetPoolAsync(home.PoolId, new Month(2030, 1), new Month(2030, 12), token: token))!.Months.Should().BeEmpty();
    }

    [Fact]
    public async Task AnAccountInAnotherCurrency_IsConvertedAtTheRatesInUse_AndACurrencyWithNoRateIsNamed()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var home = await NewHouseholdAsync(user.Id, user.Id, token);
        var recordedService = services.GetRequiredService<RecordedService>();
        await services.GetRequiredService<RateService>().SetPlanningRateAsync("GBP", 0.9m, token);

        await using (var context = database.CreateContext())
        {
            var abroad = new Account { PoolId = home.PoolId, Name = "Abroad", Currency = "EUR", StatedOn = new DateOnly(2026, 12, 31), CreatedAt = _now };
            var bread = new Record { Account = abroad, Date = new DateOnly(2027, 3, 4), Description = "A MADE-UP BAKERY", Amount = -10m, Explanation = RecordExplanation.Plots, CreatedAt = _now };
            bread.Shares.Add(new RecordShare { PlotId = home.FoodId });

            context.Add(bread);
            await context.SaveChangesAsync(token);
        }

        var march = (await recordedService.GetPoolAsync(home.PoolId, new Month(2027, 3), new Month(2027, 3), token: token))!;
        var inFrancs = (await recordedService.GetPoolAsync(home.PoolId, new Month(2027, 3), new Month(2027, 3), "CHF", token))!;

        march.Months.Single().Sums.Plots.Should().Equal(new RecordedAmount(home.FoodId, 9m));
        march.ConvertedFrom.Should().Equal("EUR");
        march.Rates.PlannedCurrencies.Should().Contain("GBP");
        inFrancs.Should().BeEquivalentTo(new { Currency = "CHF", MissingRate = "CHF" });
        inFrancs.Months.Should().BeEmpty();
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
        var account = new Account { Name = "Current", Currency = "GBP", StatedOn = new DateOnly(2026, 12, 31), CreatedAt = _now };
        var pool = new Pool { OwnerId = ownerId, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.AddRange([food, bills]);
        pool.Lines.AddRange([salary, internet]);
        pool.Accounts.Add(account);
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

    private static Record Row(Account account, DateOnly date, string description, decimal amount, RecordExplanation explanation) =>
        new() { Account = account, Date = date, Description = description, Amount = amount, Explanation = explanation, CreatedAt = _now };

    private sealed record Household(int PoolId, int FoodId, int BillsId, int TheirsId, int SalaryId);
}