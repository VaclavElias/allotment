using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Allotment.Tests.Database;

/// <summary>
/// A made-up household in a test's database, saved once through the services as its people would save it and
/// looked at from the middle of June 2027 (<see cref="Now"/>). The owner has two pools: Everyday, in euros,
/// which nobody else sees, and Together, in pounds, which has an editor and a viewer. The pound is 0.80 to the
/// euro for everybody and 0.90 for the viewer, who planned with a rate of their own. It holds the cases a change
/// to the sums or to who is handed what must not move without saying so:
/// <list type="bullet">
/// <item>Holiday, a plot of Together, is given a quarter of Everyday's income, and Car, a plot of Everyday, is given to by Together.</item>
/// <item>Streaming, a commitment in euros, is shared between Groceries, in euros, and Holiday, in pounds, and is paid each month.</item>
/// <item>The cottage, a commitment of Together, and a record of the hardware store are shared between House and Car, which the editor does not see.</item>
/// <item>Travel, the editor's own pool, has nothing to do with Together and has an income in dollars, for which nobody set a rate.</item>
/// </list>
/// Every name and figure is made up.
/// </summary>
public sealed class Household
{
    public const int Year = 2027;

    public const string OwnerName = "owner";

    public const string EditorName = "editor";

    public const string ViewerName = "viewer";

    /// <summary>
    /// When the household is looked at: the clock of <see cref="SignIn"/> stands here.
    /// </summary>
    public static readonly DateTimeOffset Now = new(Year, 6, 15, 12, 0, 0, TimeSpan.Zero);

    public static readonly Month January = new(Year, 1);

    // When it was made: the pools and plots start in the month they are added in.
    private static readonly DateTimeOffset _madeAt = new(Year, 1, 2, 9, 0, 0, TimeSpan.Zero);

    // The day of the one reference rate: the day before the household is looked at.
    private static readonly DateOnly _rateDay = new(Year, 6, 14);

    private readonly DatabaseFixture _database;

    private Household(DatabaseFixture database) => _database = database;

    public required User Owner { get; init; }

    public required User Editor { get; init; }

    public required User Viewer { get; init; }

    public required Pool Everyday { get; init; }

    public required Pool Together { get; init; }

    public required Pool Travel { get; init; }

    public required Plot Groceries { get; init; }

    public required Plot Car { get; init; }

    public required Plot Buffer { get; init; }

    public required Plot Holiday { get; init; }

    public required Plot House { get; init; }

    public required Plot Tickets { get; init; }

    public required PlannedLine Salary { get; init; }

    public required PlannedLine CarInsurance { get; init; }

    public required PlannedLine Streaming { get; init; }

    public required PlannedLine RentReceived { get; init; }

    public required PlannedLine Cottage { get; init; }

    public required PlannedLine Ferry { get; init; }

    public required PlannedLine Royalties { get; init; }

    public required BankAccount Current { get; init; }

    public required BankAccount Joint { get; init; }

    public required BankAccount EuroCard { get; init; }

    public required IReadOnlyList<AllotmentRule> Rules { get; init; }

    /// <summary>
    /// The records as they were added: what was said of them since is in the database, not here.
    /// </summary>
    public required IReadOnlyList<Record> Records { get; init; }

    public IReadOnlyList<Pool> Pools => [Everyday, Together, Travel];

    public IReadOnlyList<Plot> Plots => [Groceries, Car, Buffer, Holiday, House, Tickets];

    public IReadOnlyList<PlannedLine> Lines => [Salary, CarInsurance, Streaming, RentReceived, Cottage, Ferry, Royalties];

    /// <summary>
    /// Saves a household of its own in the database, with three new people.
    /// </summary>
    public static async Task<Household> CreateAsync(DatabaseFixture database, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(database);

        var owner = await database.CreateUserAsync(token);
        var editor = await database.CreateUserAsync(token);
        var viewer = await database.CreateUserAsync(token);
        var clock = new StandingClock(_madeAt);

        await SetRateAsync(database, token);

        await using var services = database.CreateServicesFor(owner, clock);
        var pools = services.GetRequiredService<PoolService>();
        var plots = services.GetRequiredService<PlotService>();
        var lines = services.GetRequiredService<PlannedLineService>();
        var rules = services.GetRequiredService<AllotmentRuleService>();

        var everyday = await database.MadePoolAsync(pools.CreateAsync("Everyday", "EUR", token), token);
        await pools.SetOpeningAsync(everyday.Id, January, 150m, token);
        var groceries = await database.MadePlotAsync(plots.CreateAsync(everyday.Id, "Groceries", token), token);
        var car = await database.MadePlotAsync(plots.CreateAsync(everyday.Id, "Car", token), token);
        await plots.SetOpeningAsync(car.Id, January, 300m, token);
        var buffer = await database.MadePlotAsync(plots.CreateAsync(everyday.Id, "Buffer", token), token);
        await plots.SetTargetAsync(buffer.Id, 600m, new Month(Year, 6), token);

        var together = await database.MadePoolAsync(pools.CreateAsync("Together", "GBP", token), token);
        await pools.SetOpeningAsync(together.Id, January, 20m, token);
        var holiday = await database.MadePlotAsync(plots.CreateAsync(together.Id, "Holiday", token), token);
        var house = await database.MadePlotAsync(plots.CreateAsync(together.Id, "House", token), token);

        var salary = await database.MadeLineAsync(lines.CreateAsync(everyday.Id, PlannedLineKind.Income, Line("Salary", 2000m, "EUR", Day(1, 25), 1), token), token);
        var carInsurance = await database.MadeLineAsync(lines.CreateAsync(everyday.Id, PlannedLineKind.Commitment, Line("Car insurance", 365.25m, "EUR", Day(3, 1), 12, new PlannedShareInput(car.Id)), token), token);
        var streaming = await database.MadeLineAsync(lines.CreateAsync(everyday.Id, PlannedLineKind.Commitment, Line("Streaming", 10.04m, "EUR", Day(1, 10), 1, new PlannedShareInput(groceries.Id), new PlannedShareInput(holiday.Id)), token), token);
        var rentReceived = await database.MadeLineAsync(lines.CreateAsync(together.Id, PlannedLineKind.Income, Line("Rent received", 300m, "GBP", Day(1, 5), 1), token), token);
        var cottage = await database.MadeLineAsync(lines.CreateAsync(together.Id, PlannedLineKind.Commitment, Line("Cottage", 30m, "GBP", Day(1, 15), 1, new PlannedShareInput(house.Id), new PlannedShareInput(car.Id)), token), token);
        var ferry = await database.MadeLineAsync(lines.CreateAsync(together.Id, PlannedLineKind.Commitment, Line("Ferry", 120.07m, "EUR", Day(8, 20), 0, new PlannedShareInput(house.Id)), token), token);

        List<AllotmentRule> allotted =
        [
            await database.MadeAllotmentRuleAsync(rules.CreateAsync(everyday.Id, new AllotmentRuleInput { PlotId = groceries.Id, Kind = AllotmentRuleKind.Fixed, Amount = 400m, Currency = "EUR", FromMonth = January }, token), token),
            await database.MadeAllotmentRuleAsync(rules.CreateAsync(everyday.Id, new AllotmentRuleInput { PlotId = car.Id, Kind = AllotmentRuleKind.Needs, FromMonth = January }, token), token),
            await database.MadeAllotmentRuleAsync(rules.CreateAsync(everyday.Id, new AllotmentRuleInput { PlotId = buffer.Id, Kind = AllotmentRuleKind.Target, FromMonth = January }, token), token),
            await database.MadeAllotmentRuleAsync(rules.CreateAsync(everyday.Id, new AllotmentRuleInput { PlotId = holiday.Id, Kind = AllotmentRuleKind.Percentage, Percentage = 25m, FromMonth = January }, token), token),
            await database.MadeAllotmentRuleAsync(rules.CreateAsync(together.Id, new AllotmentRuleInput { PlotId = house.Id, Kind = AllotmentRuleKind.Needs, FromMonth = January }, token), token),
            await database.MadeAllotmentRuleAsync(rules.CreateAsync(together.Id, new AllotmentRuleInput { PlotId = holiday.Id, Kind = AllotmentRuleKind.Fixed, Amount = 50m, Currency = "GBP", FromMonth = January }, token), token),
            await database.MadeAllotmentRuleAsync(rules.CreateAsync(together.Id, new AllotmentRuleInput { PlotId = car.Id, Kind = AllotmentRuleKind.Fixed, Amount = 25m, Currency = "GBP", FromMonth = January }, token), token)
        ];

        var accounts = services.GetRequiredService<BankAccountService>();
        var current = await database.MadeAccountAsync(accounts.CreateAsync(everyday.Id, new BankAccountInput { Name = "Current", Currency = "EUR", Balance = 2500m, BalanceDate = _rateDay }, token), token);
        var joint = await database.MadeAccountAsync(accounts.CreateAsync(together.Id, new BankAccountInput { Name = "Joint", Currency = "GBP", Balance = 900m, BalanceDate = _rateDay }, token), token);
        var euroCard = await database.MadeAccountAsync(accounts.CreateAsync(together.Id, new BankAccountInput { Name = "Euro card", Currency = "EUR", Balance = -20.03m, BalanceDate = _rateDay }, token), token);

        var book = new Book(services.GetRequiredService<RecordService>(), services.GetRequiredService<ExplainingService>(), token);

        // Everyday's account: what the plan says, a transfer to the joint account, and what was said by hand.
        await book.AddAsync(current, "ACME PAYROLL", 2000m, ExplanationInput.Line(salary.Id), Monthly(25, 1, 5));
        await book.AddAsync(current, "STREAMBOX", -10.04m, ExplanationInput.Line(streaming.Id), Monthly(10, 1, 6));
        await book.AddAsync(current, "MOTOR COVER", -365.25m, ExplanationInput.Line(carInsurance.Id), Day(3, 1));
        await book.AddAsync(current, "TO JOINT", -200m, ExplanationInput.Of(RecordExplanation.Transfer), Day(2, 1));
        await book.AddAsync(current, "CORNER GROCER", -82.30m, ExplanationInput.Plots(new RecordShareInput(groceries.Id)), Day(2, 3));
        await book.AddAsync(current, "CORNER GROCER REFUND", 12m, ExplanationInput.Plots(new RecordShareInput(groceries.Id)), Day(4, 12));
        await book.AddAsync(current, "A GIFT", 50m, null, Day(5, 2));
        await book.AddAsync(current, "CASH MACHINE", -7.77m, null, Day(6, 5));

        // The joint account: the hardware store is shared with Car, the garage waits for its rule, and the
        // gym is paid twice and said nothing of, so it can be made a planned line.
        await book.AddAsync(joint, "TENANT", 300m, ExplanationInput.Line(rentReceived.Id), Monthly(5, 1, 6));
        await book.AddAsync(joint, "COTTAGE CO", -30m, ExplanationInput.Line(cottage.Id), Monthly(15, 1, 6));
        await book.AddAsync(joint, "FROM EVERYDAY", 160m, ExplanationInput.Of(RecordExplanation.Transfer), Day(2, 1));
        await book.AddAsync(joint, "HARDWARE STORE", -45.01m, ExplanationInput.Plots(new RecordShareInput(house.Id), new RecordShareInput(car.Id)), Day(3, 20));
        await book.AddAsync(joint, "VILLAGE GARAGE", -18.40m, null, Day(4, 8));
        await book.AddAsync(joint, "GYM CLUB", -25m, null, Monthly(3, 5, 6));
        await book.AddAsync(euroCard, "FERRY DEPOSIT", -20.03m, ExplanationInput.Plots(new RecordShareInput(holiday.Id)), Day(5, 20));

        // The rules for records come last: the one of the garage finds its record and gives it to Car.
        var recordRules = services.GetRequiredService<RecordRuleService>();
        TestChanges.MadeIdOf(await recordRules.CreateAsync(everyday.Id, new RecordRuleInput { Contains = "grocer", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = groceries.Id }, token));
        TestChanges.MadeIdOf(await recordRules.CreateAsync(together.Id, new RecordRuleInput { Contains = "cottage co", Direction = RecordDirection.Out, Explanation = RecordExplanation.Line, PlannedLineId = cottage.Id }, token));
        TestChanges.MadeIdOf(await recordRules.CreateAsync(together.Id, new RecordRuleInput { Contains = "garage", Direction = RecordDirection.Out, Explanation = RecordExplanation.Plots, PlotId = car.Id }, token));

        await database.AddMemberAsync(together.Id, editor.Id, PoolRole.Editor, token);
        await database.AddMemberAsync(together.Id, viewer.Id, PoolRole.Viewer, token);

        await using var viewers = database.CreateServicesFor(viewer, clock);
        await viewers.GetRequiredService<RateService>().SetPlanningRateAsync("GBP", 0.90m, token);

        await using var editors = database.CreateServicesFor(editor, clock);
        var travel = await database.MadePoolAsync(editors.GetRequiredService<PoolService>().CreateAsync("Travel", "EUR", token), token);
        var tickets = await database.MadePlotAsync(editors.GetRequiredService<PlotService>().CreateAsync(travel.Id, "Tickets", token), token);
        var royalties = await database.MadeLineAsync(editors.GetRequiredService<PlannedLineService>().CreateAsync(travel.Id, PlannedLineKind.Income, Line("Royalties", 50m, "USD", Day(1, 20), 1), token), token);

        // The records as they are stored, in the order they were added.
        List<Record> records;

        await using (var context = database.CreateContext())
        {
            records = await context.Records.AsNoTracking().Where(record => book.RecordIds.Contains(record.Id)).OrderBy(record => record.Id).ToListAsync(token);
        }

        return new Household(database)
        {
            Owner = owner,
            Editor = editor,
            Viewer = viewer,
            Everyday = everyday,
            Together = together,
            Travel = travel,
            Groceries = groceries,
            Car = car,
            Buffer = buffer,
            Holiday = holiday,
            House = house,
            Tickets = tickets,
            Salary = salary,
            CarInsurance = carInsurance,
            Streaming = streaming,
            RentReceived = rentReceived,
            Cottage = cottage,
            Ferry = ferry,
            Royalties = royalties,
            Current = current,
            Joint = joint,
            EuroCard = euroCard,
            Rules = allotted,
            Records = records
        };
    }

    /// <summary>
    /// Builds the services with one of the household's people signed in, on the day it is looked at.
    /// </summary>
    public ServiceProvider SignIn(User person, IInterceptor? interceptor = null) => _database.CreateServicesFor(person, new StandingClock(Now), interceptor);

    /// <summary>
    /// One of the three by what they are to Together, as a test's data names them: <see cref="OwnerName"/>,
    /// <see cref="EditorName"/> or <see cref="ViewerName"/>.
    /// </summary>
    public User PersonOf(string who) => who switch
    {
        OwnerName => Owner,
        EditorName => Editor,
        ViewerName => Viewer,
        _ => throw new ArgumentException($"The household has an owner, an editor and a viewer, and nobody called '{who}'.", nameof(who))
    };

    /// <summary>
    /// The pools a person sees, in the order they were made.
    /// </summary>
    public IReadOnlyList<Pool> PoolsSeenBy(User person)
    {
        ArgumentNullException.ThrowIfNull(person);

        if (person.Id == Owner.Id) return [Everyday, Together];

        return person.Id == Editor.Id ? [Together, Travel] : [Together];
    }

    /// <summary>
    /// The plots of those pools.
    /// </summary>
    public IReadOnlyList<Plot> PlotsSeenBy(User person) => [.. Plots.Where(plot => PoolsSeenBy(person).Any(pool => pool.Id == plot.PoolId))];

    /// <summary>
    /// The one record of a description, such as the hardware store's.
    /// </summary>
    public Record RecordOf(string description) => Records.Single(record => record.Description == description);

    public string PoolName(int poolId) => Pools.Single(pool => pool.Id == poolId).Name;

    public string PlotName(int plotId) => Plots.Single(plot => plot.Id == plotId).Name;

    public string LineName(int lineId) => Lines.Single(line => line.Id == lineId).Name;

    /// <summary>
    /// A rule said in words, since a rule has no name: <c>Percentage from Everyday to Holiday</c>.
    /// </summary>
    public string RuleName(int ruleId)
    {
        var rule = Rules.Single(rule => rule.Id == ruleId);

        return $"{rule.Kind} from {PoolName(rule.PoolId)} to {PlotName(rule.PlotId)}";
    }

    // The pound's reference rate, the same for everybody, stored once however many households a database holds.
    private static async Task SetRateAsync(DatabaseFixture database, CancellationToken token)
    {
        await using var context = database.CreateContext();

        if (await context.ExchangeRates.AnyAsync(rate => rate.Currency == "GBP" && rate.Date == _rateDay, token)) return;

        context.ExchangeRates.Add(new ExchangeRate { Date = _rateDay, Currency = "GBP", Rate = 0.80m });
        await context.SaveChangesAsync(token);
    }

    private static PlannedLineInput Line(string name, decimal amount, string currency, DateOnly startsOn, int intervalMonths, params PlannedShareInput[] shares) =>
        new() { Name = name, Amount = amount, Currency = currency, StartsOn = startsOn, IntervalMonths = intervalMonths, Shares = shares };

    private static DateOnly Day(int month, int day) => new(Year, month, day);

    // The same day of each month, from one month to another.
    private static DateOnly[] Monthly(int day, int firstMonth, int lastMonth) => [.. Enumerable.Range(firstMonth, lastMonth - firstMonth + 1).Select(month => Day(month, day))];

    // Adds records to an account as typed by hand, and says of them what the household said.
    private sealed class Book(RecordService records, ExplainingService explaining, CancellationToken token)
    {
        public List<int> RecordIds { get; } = [];

        public async Task AddAsync(BankAccount account, string description, decimal amount, ExplanationInput? said, params DateOnly[] days)
        {
            var added = new List<int>();

            foreach (var day in days)
            {
                added.Add(TestChanges.MadeIdOf(await records.CreateAsync(account.Id, new RecordInput { Date = day, Description = description, Amount = amount }, token)));
            }

            RecordIds.AddRange(added);

            if (said is not null) await explaining.ExplainAsync(added, said, token);
        }
    }
}