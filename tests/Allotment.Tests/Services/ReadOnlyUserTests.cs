using System.Reflection;
using System.Text;

namespace Allotment.Tests.Services;

/// <summary>
/// A read-only user, the demo's, can change nothing. Every public method of a service that is not a query has
/// a call here, and a method without one fails <see cref="EveryChangingMethod_HasACallHere"/>, so a new method
/// cannot forget the guard unnoticed.
/// </summary>
public class ReadOnlyUserTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly Type[] _services = [typeof(PoolService), typeof(PlotService), typeof(PlannedLineService), typeof(AllotmentRuleService), typeof(RateService), typeof(UserSettingsService), typeof(AccountService), typeof(BankAccountService), typeof(RecordService), typeof(ExplainingService), typeof(RecordRuleService), typeof(StatementImportService)];

    // A made-up statement in the shape of Lloyds Bank's export, with one row the seed's account does not have.
    private static readonly byte[] _statement = Encoding.UTF8.GetBytes("""
        Transaction Date,Transaction Type,Sort Code,Account Number,Transaction Description,Debit Amount,Credit Amount,Balance
        20/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,483.00
        """);

    // One call per changing method, each of which changes something for an ordinary user.
    private static readonly Dictionary<string, Func<Seed, IServiceProvider, CancellationToken, Task>> _calls = new()
    {
        ["PoolService.CreateAsync(String, String, CancellationToken)"] = (_, services, token) => services.GetRequiredService<PoolService>().CreateAsync("New", "EUR", token),
        ["PoolService.RenameAsync(Int32, String, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PoolService>().RenameAsync(seed.PoolId, "Changed", token),
        ["PoolService.SetColourAsync(Int32, Nullable`1, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PoolService>().SetColourAsync(seed.PoolId, Colour.Sky, token),
        ["PoolService.SetOpeningAsync(Int32, Month, Decimal, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PoolService>().SetOpeningAsync(seed.PoolId, new Month(2027, 3), 400m, token),
        ["PoolService.StartAgainAsync(Int32, Month, Decimal, IReadOnlyDictionary`2, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PoolService>().StartAgainAsync(seed.PoolId, new Month(2027, 4), 250m, new Dictionary<int, decimal> { [seed.PlotId] = 60m }, token),
        ["PoolService.DeleteAsync(Int32, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PoolService>().DeleteAsync(seed.PoolId, token),
        ["PlotService.CreateAsync(Int32, String, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().CreateAsync(seed.PoolId, "New", token),
        ["PlotService.RenameAsync(Int32, String, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().RenameAsync(seed.PlotId, "Changed", token),
        ["PlotService.SetColourAsync(Int32, Nullable`1, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().SetColourAsync(seed.PlotId, Colour.Ivy, token),
        ["PlotService.SetOpeningAsync(Int32, Month, Decimal, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().SetOpeningAsync(seed.PlotId, new Month(2027, 3), 75m, token),
        ["PlotService.SetTargetAsync(Int32, Nullable`1, Nullable`1, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().SetTargetAsync(seed.PlotId, 900m, new Month(2027, 9), token),
        ["PlotService.DeleteAsync(Int32, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlotService>().DeleteAsync(seed.PlotId, token),
        ["PlannedLineService.CreateAsync(Int32, PlannedLineKind, PlannedLineInput, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlannedLineService>().CreateAsync(seed.PoolId, PlannedLineKind.Income, LineInput("New", 100m), token),
        ["PlannedLineService.UpdateAsync(Int32, PlannedLineInput, Byte[], CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlannedLineService>().UpdateAsync(seed.LineId, LineInput("Changed", 45m), seed.LineVersion, token),
        ["PlannedLineService.ChangeFromAsync(Int32, DateOnly, Decimal, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlannedLineService>().ChangeFromAsync(seed.LineId, new DateOnly(2027, 6, 1), 1000m, token),
        ["PlannedLineService.DeleteAsync(Int32, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<PlannedLineService>().DeleteAsync(seed.LineId, token),
        ["AllotmentRuleService.CreateAsync(Int32, AllotmentRuleInput, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<AllotmentRuleService>().CreateAsync(seed.PoolId, RuleInput(seed, AllotmentRuleKind.Target), token),
        ["AllotmentRuleService.UpdateAsync(Int32, AllotmentRuleInput, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<AllotmentRuleService>().UpdateAsync(seed.RuleId, RuleInput(seed, AllotmentRuleKind.Needs), token),
        ["AllotmentRuleService.DeleteAsync(Int32, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<AllotmentRuleService>().DeleteAsync(seed.RuleId, token),
        ["RateService.SetPlanningRateAsync(String, Decimal, CancellationToken)"] = (_, services, token) => services.GetRequiredService<RateService>().SetPlanningRateAsync("USD", 1.5m, token),
        ["RateService.ClearPlanningRateAsync(String, CancellationToken)"] = (_, services, token) => services.GetRequiredService<RateService>().ClearPlanningRateAsync("USD", token),
        ["UserSettingsService.SetPrimaryColourAsync(Nullable`1, CancellationToken)"] = (_, services, token) => services.GetRequiredService<UserSettingsService>().SetPrimaryColourAsync(Colour.Park, token),
        ["UserSettingsService.SetDensityAsync(Density, CancellationToken)"] = (_, services, token) => services.GetRequiredService<UserSettingsService>().SetDensityAsync(Density.Compact, token),
        ["UserSettingsService.SetSummaryCurrencyAsync(String, CancellationToken)"] = (_, services, token) => services.GetRequiredService<UserSettingsService>().SetSummaryCurrencyAsync("CHF", token),
        ["UserSettingsService.SetSeasonAsync(Season, Boolean, CancellationToken)"] = (_, services, token) => services.GetRequiredService<UserSettingsService>().SetSeasonAsync(Season.Spring, true, token),
        ["AccountService.DeleteDataAsync(CancellationToken)"] = (_, services, token) => services.GetRequiredService<AccountService>().DeleteDataAsync(token),
        ["AccountService.DeleteAccountAsync(CancellationToken)"] = (_, services, token) => services.GetRequiredService<AccountService>().DeleteAccountAsync(token),
        ["BankAccountService.CreateAsync(Int32, BankAccountInput, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<BankAccountService>().CreateAsync(seed.PoolId, BankAccountInput("New", 10m), token),
        ["BankAccountService.UpdateAsync(Int32, BankAccountInput, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<BankAccountService>().UpdateAsync(seed.BankAccountId, BankAccountInput("Changed", 75m), token),
        ["BankAccountService.DeleteAsync(Int32, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<BankAccountService>().DeleteAsync(seed.BankAccountId, token),
        ["RecordService.CreateAsync(Int32, RecordInput, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<RecordService>().CreateAsync(seed.BankAccountId, RecordInput("New", -12m), token),
        ["RecordService.UpdateAsync(Int32, RecordInput, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<RecordService>().UpdateAsync(seed.RecordId, RecordInput("Changed", -7m), token),
        ["RecordService.SetNoteAsync(Int32, String, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<RecordService>().SetNoteAsync(seed.RecordId, "A note", token),
        ["RecordService.SetNotesAsync(IReadOnlyCollection`1, String, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<RecordService>().SetNotesAsync([seed.RecordId], "A note", token),
        ["RecordService.DeleteAsync(Int32, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<RecordService>().DeleteAsync(seed.RecordId, token),
        ["ExplainingService.ExplainAsync(IReadOnlyCollection`1, ExplanationInput, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<ExplainingService>().ExplainAsync([seed.RecordId], ExplanationInput.Plots(new RecordShareInput(seed.PlotId)), token),
        ["ExplainingService.ExplainByLinesAsync(IReadOnlyDictionary`2, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<ExplainingService>().ExplainByLinesAsync(new Dictionary<int, int> { [seed.PayId] = seed.LineId }, token),
        ["ExplainingService.PlanAsync(Int32, PlanInput, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<ExplainingService>().PlanAsync(seed.PoolId, PlanInput(seed), token),
        ["RecordRuleService.CreateAsync(Int32, RecordRuleInput, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<RecordRuleService>().CreateAsync(seed.PoolId, new RecordRuleInput { Contains = "grocer", Explanation = RecordExplanation.Transfer }, token),
        ["RecordRuleService.SetTextAsync(Int32, String, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<RecordRuleService>().SetTextAsync(seed.RecordRuleId, "grocer", token),
        ["RecordRuleService.DeleteAsync(Int32, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<RecordRuleService>().DeleteAsync(seed.RecordRuleId, token),
        ["StatementImportService.CreateAsync(Int32, Byte[], StatementPreview, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<StatementImportService>().ReadInAsync(seed.BankAccountId, _statement, token),
        ["StatementImportService.DeleteAsync(Int32, CancellationToken)"] = (seed, services, token) => services.GetRequiredService<StatementImportService>().DeleteAsync(seed.ImportId, token)
    };

    public static TheoryData<string> Calls => [.. _calls.Keys];

    [Fact]
    public void EveryChangingMethod_HasACallHere()
    {
        var changingMethods = _services
            .SelectMany(service => service.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(method => !method.IsSpecialName && !method.Name.StartsWith("Get", StringComparison.Ordinal))
            .Select(method => $"{method.DeclaringType!.Name}.{method.Name}({string.Join(", ", method.GetParameters().Select(parameter => parameter.ParameterType.Name))})");

        changingMethods.Should().BeEquivalentTo(_calls.Keys, "a method that changes something needs a call in ReadOnlyUserTests, which proves a read-only user cannot use it");
    }

    // The list above is written by hand. A registered service that works for the signed-in user is given
    // CurrentUser, so one that also has a method that is no query belongs on the list, whoever adds it.
    [Fact]
    public void EveryServiceThatChangesSomethingForItsUser_IsOnTheList()
    {
        var changingServices = new ServiceCollection()
            .AddAllotmentServices("Server=never-opened")
            .Select(descriptor => descriptor.ImplementationType ?? descriptor.ServiceType)
            .Where(type => type.Assembly == typeof(PoolService).Assembly)
            .Where(type => type.GetConstructors().Any(constructor => constructor.GetParameters().Any(parameter => parameter.ParameterType == typeof(CurrentUser))))
            .Where(type => type
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Any(method => !method.IsSpecialName && !method.Name.StartsWith("Get", StringComparison.Ordinal)));

        changingServices.Should().BeEquivalentTo(_services, "a service that changes something for its user joins the list of ReadOnlyUserTests, so its methods are found");
    }

    [Theory]
    [MemberData(nameof(Calls))]
    public async Task ForAReadOnlyUser_TheCallChangesNothing(string call)
    {
        var token = TestContext.Current.CancellationToken;
        var seed = await SeedAsync(token);
        await using var services = database.CreateServicesFor(seed.User, isReadOnly: true);
        var before = await SnapshotAsync(seed.User.Id, token);
        var refusals = 0;
        var notices = 0;
        services.GetRequiredService<CurrentUser>().ChangeRefused += () => refusals++;
        services.GetRequiredService<ChangeNotifier>().Changed += _ => notices++;

        var work = () => _calls[call](seed, services, token);

        // A change that says how it ended says that the user is read only. Of the others, a method that
        // returns what it creates cannot quietly do nothing, so it throws; every other one returns.
        if (SaysHowItEnded(call))
        {
            (await EndOfAsync(work())).Should().Be(ChangeResult.ReadOnly);
        }
        else if (call.Contains(".CreateAsync(", StringComparison.Ordinal))
        {
            await work.Should().ThrowAsync<InvalidOperationException>().WithMessage("*read only*");
        }
        else
        {
            await work.Should().NotThrowAsync();
        }

        refusals.Should().Be(1);
        notices.Should().Be(0, "a change that was refused tells no page that something changed");
        (await SnapshotAsync(seed.User.Id, token)).Should().Be(before);
    }

    // Without this a call that changes nothing for anybody would pass the test above and prove nothing.
    [Theory]
    [MemberData(nameof(Calls))]
    public async Task ForAnOrdinaryUser_TheSameCallChangesSomething(string call)
    {
        var token = TestContext.Current.CancellationToken;
        var seed = await SeedAsync(token);
        await using var services = database.CreateServicesFor(seed.User);
        var before = await SnapshotAsync(seed.User.Id, token);

        await _calls[call](seed, services, token);

        (await SnapshotAsync(seed.User.Id, token)).Should().NotBe(before);
    }

    [Fact]
    public async Task IsReadOnly_FollowsTheSignedInUser()
    {
        var token = TestContext.Current.CancellationToken;
        var (ordinary, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = ordinary;
        await using var readOnly = database.CreateServicesFor(user, isReadOnly: true);

        ordinary.GetRequiredService<CurrentUser>().IsReadOnly.Should().BeFalse();
        readOnly.GetRequiredService<CurrentUser>().IsReadOnly.Should().BeTrue();
        readOnly.GetRequiredService<CurrentUser>().GetId().Should().Be(user.Id);
    }

    [Fact]
    public async Task AReadOnlyUser_StillReadsEverything()
    {
        var token = TestContext.Current.CancellationToken;
        var user = await NewUserAsync(token);

        await using (var services = database.CreateServicesFor(user))
        {
            await services.GetRequiredService<UserSettingsService>().SetPrimaryColourAsync(Colour.Heather, token);
        }

        await using var readOnly = database.CreateServicesFor(user, isReadOnly: true);

        (await readOnly.GetRequiredService<UserSettingsService>().GetAsync(token)).PrimaryColour.Should().Be(Colour.Heather);
    }

    // Whether the method a call stands for answers with how the change ended: by its name and its parameters,
    // as the keys are written.
    private static bool SaysHowItEnded(string call) => _services
        .SelectMany(service => service.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        .Single(method => call == $"{method.DeclaringType!.Name}.{method.Name}({string.Join(", ", method.GetParameters().Select(parameter => parameter.ParameterType.Name))})")
        .ReturnType is var returned && (returned == typeof(Task<ChangeResult>) || returned == typeof(Task<StatementAnswer>));

    // How a change that says so ended.
    private static async Task<ChangeResult?> EndOfAsync(Task work) => work switch
    {
        Task<ChangeResult> change => await change,
        Task<StatementAnswer> reading => (await reading).Result,
        _ => null
    };

    private async Task<User> NewUserAsync(CancellationToken token)
    {
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await services.DisposeAsync();

        return user;
    }

    private static PlannedLineInput LineInput(string name, decimal amount) => new() { Name = name, Amount = amount, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 25), IntervalMonths = 1 };

    private static AllotmentRuleInput RuleInput(Seed seed, AllotmentRuleKind kind) => new() { PlotId = seed.PlotId, Kind = kind, FromMonth = new Month(2027, 1) };

    private static BankAccountInput BankAccountInput(string name, decimal balance) => new() { Name = name, Currency = "GBP", Balance = balance };

    private static RecordInput RecordInput(string description, decimal amount) => new() { Date = new DateOnly(2027, 1, 12), Description = description, Amount = amount };

    // "Plan this" for the seed's record of money out, which nobody said anything of.
    private static PlanInput PlanInput(Seed seed) => new()
    {
        Kind = PlannedLineKind.Commitment,
        Line = LineInput("Groceries", 41.20m) with { Shares = [new PlannedShareInput(seed.PlotId)] },
        Records = [new RepeatedRecord(seed.RecordId, new DateOnly(2027, 1, 12), -41.20m, RecordExplanation.None)]
    };

    // A user with a pool, a plot in it, an income, an allotment, an account with two records typed by hand,
    // money out and money in, and one read from a statement, a record rule that finds none of them, and a
    // planning rate, for the calls to change.
    private async Task<Seed> SeedAsync(CancellationToken token)
    {
        var user = await NewUserAsync(token);
        var now = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
        var january = new Month(2027, 1);

        var plot = new Plot { Name = "Rent", StartsOn = january, CreatedAt = now };
        var pool = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = january, CreatedAt = now };
        var line = new PlannedLine { Kind = PlannedLineKind.Income, Name = "Salary", Amount = 2400m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 25), IntervalMonths = 1, CreatedAt = now };
        pool.Plots.Add(plot);
        pool.Lines.Add(line);

        var rule = new AllotmentRule { Plot = plot, Kind = AllotmentRuleKind.Fixed, Amount = 100m, Currency = "GBP", FromMonth = new Month(2027, 1) };
        pool.Rules.Add(rule);

        var record = new Record { Date = new DateOnly(2027, 1, 12), Description = "Corner Grocer", Amount = -41.20m, CreatedAt = now };
        var account = new BankAccount { Name = "Current", Currency = "GBP", StatedBalance = 500m, StatedOn = new DateOnly(2026, 12, 31), CreatedAt = now };
        var import = new StatementImport { UserId = user.Id, Reader = "Made-up Bank", RowsRead = 1, RowsNew = 1, FirstDate = new DateOnly(2027, 1, 14), LastDate = new DateOnly(2027, 1, 14), ImportedAt = now };
        var pay = new Record { Date = new DateOnly(2027, 1, 25), Description = "A MADE-UP EMPLOYER", Amount = 2400m, Explanation = RecordExplanation.Income, CreatedAt = now };
        var recordRule = new RecordRule { Contains = "no record has these words", Explanation = RecordExplanation.Transfer };
        account.Records.Add(record);
        account.Records.Add(pay);
        pool.RecordRules.Add(recordRule);
        account.Records.Add(new Record { Import = import, Date = new DateOnly(2027, 1, 14), Description = "WATER CO", Amount = -18m, RowKey = new string('b', 64), CreatedAt = now });
        account.Imports.Add(import);
        pool.BankAccounts.Add(account);

        await using var context = database.CreateContext();

        context.Add(pool);
        context.Add(new PlanningRate { UserId = user.Id, Currency = "USD", Rate = 1.2m });
        await context.SaveChangesAsync(token);

        return new Seed(user, pool.Id, plot.Id, line.Id, line.Version, rule.Id, account.Id, record.Id, import.Id, pay.Id, recordRule.Id);
    }

    // Everything the user owns, as text: two snapshots are equal only when nothing of theirs differs.
    private async Task<string> SnapshotAsync(int userId, CancellationToken token)
    {
        await using var context = database.CreateContext();

        var user = await context.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == userId, token);

        if (user is null) return "no user";

        var pools = await context.Pools.AsNoTracking()
            .Where(pool => pool.OwnerId == userId)
            .Include(pool => pool.Plots)
            .Include(pool => pool.Lines)
            .Include(pool => pool.Rules)
            .Include(pool => pool.RecordRules)
            .Include(pool => pool.BankAccounts)
            .ThenInclude(account => account.Records)
            .ThenInclude(record => record.Shares)
            .AsSplitQuery()
            .OrderBy(pool => pool.Id)
            .ToListAsync(token);

        var lines = pools.SelectMany(pool => pool.Plots
            .OrderBy(plot => plot.Id)
            .Select(plot => $"plot {plot.Name} {plot.Colour} {plot.StartsOn} {plot.OpeningBalance} {plot.Target} {plot.TargetMonth}")
            .Concat(pool.Lines.OrderBy(line => line.Id).Select(line => $"line {line.Name} {line.Amount} {line.Currency} {line.StartsOn} {line.IntervalMonths} {line.EndsOn}"))
            .Concat(pool.Rules.OrderBy(rule => rule.Id).Select(rule => $"rule {rule.PlotId} {rule.Kind} {rule.Amount} {rule.Currency} {rule.Percentage} {rule.FromMonth} {rule.UntilMonth}"))
            .Concat(pool.BankAccounts.OrderBy(account => account.Id).Select(account => $"account {account.Name} {account.Currency} {account.NumberEnd} {account.StatedBalance} {account.StatedOn}"))
            .Concat(pool.BankAccounts.SelectMany(account => account.Records).OrderBy(record => record.Id).Select(record => $"record {record.Date} {record.Description} {record.Amount} {record.Note} {record.Explanation} {record.PlannedLineId} {string.Join(',', record.Shares.Select(share => share.PlotId))}"))
            .Concat(pool.RecordRules.OrderBy(rule => rule.Id).Select(rule => $"record rule {rule.Contains} {rule.Direction} {rule.Explanation} {rule.PlannedLineId} {rule.PlotId}"))
            .Prepend($"pool {pool.Name} {pool.Currency} {pool.Colour} {pool.StartsOn} {pool.OpeningRemainder}"));

        var rates = await context.PlanningRates.AsNoTracking()
            .Where(rate => rate.UserId == userId)
            .OrderBy(rate => rate.Currency)
            .Select(rate => $"rate {rate.Currency} {rate.Rate}")
            .ToListAsync(token);

        return string.Join('\n', lines.Concat(rates).Prepend($"settings {user.Settings.PrimaryColour} {user.Settings.Density} {user.Settings.SummaryCurrency} {user.Settings.Season} {user.Settings.ReduceMotion}"));
    }

    private sealed record Seed(User User, int PoolId, int PlotId, int LineId, byte[] LineVersion, int RuleId, int BankAccountId, int RecordId, int ImportId, int PayId, int RecordRuleId);
}