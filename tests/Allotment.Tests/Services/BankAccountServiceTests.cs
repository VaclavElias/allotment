namespace Allotment.Tests.Services;

public class BankAccountServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    // The day an account's balance is said for where a test says nothing else: before every record of the tests.
    private static readonly DateOnly _yearEnd = new(2026, 12, 31);

    [Fact]
    public async Task ACreatedAccount_HasItsNameTrimmed_IsLastInItsPool_AndHoldsWhatWasSaid()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var accountService = services.GetRequiredService<BankAccountService>();
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Records) ? 1 : 0;

        var current = await database.MadeAccountAsync(accountService.CreateAsync(pool.Id, Input("  Current  ", balance: 1250.456m, numberEnd: " 5678 "), token), token);
        var savings = await database.MadeAccountAsync(accountService.CreateAsync(pool.Id, Input("Savings", currency: "EUR", numberEnd: "  "), token), token);

        current.Name.Should().Be("Current");
        current.NumberEnd.Should().Be("5678");
        current.StatedBalance.Should().Be(1250.46m);
        current.StatedOn.Should().Be(_yearEnd);
        savings.NumberEnd.Should().BeNull();
        savings.Currency.Should().Be("EUR", "an account need not be in its pool's currency");
        savings.Position.Should().BeGreaterThan(current.Position);
        changes.Should().Be(2);

        var accounts = await accountService.GetPoolAccountsAsync(pool.Id, token);
        accounts.Select(account => account.Name).Should().Equal("Current", "Savings");
        accounts[0].Should().BeEquivalentTo(new { Id = current.Id, PoolId = pool.Id, Currency = "GBP", Balance = 1250.46m, Records = 0, LastDate = (DateOnly?)null, Holds = new Money(1250.46m, "GBP") });
    }

    [Theory]
    [InlineData("", "GBP", null)]
    [InlineData("   ", "GBP", null)]
    [InlineData("Current", "XXX", null)]
    [InlineData("Current", "GBP", "123")]
    [InlineData("Current", "GBP", "12345")]
    [InlineData("Current", "GBP", "12a4")]
    public async Task WhatCannotBeStored_IsRefused(string name, string currency, string? numberEnd)
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var accountService = services.GetRequiredService<BankAccountService>();
        var existing = await accountService.CreateAsync(pool.Id, Input("Existing"), token);

        var created = await accountService.CreateAsync(pool.Id, Input(name, currency: currency, numberEnd: numberEnd), token);
        var updated = await accountService.UpdateAsync(existing.Id, Input(name, currency: currency, numberEnd: numberEnd), token);

        created.Outcome.Should().Be(ChangeOutcome.Refused);
        created.Refusal.Should().NotBeNullOrWhiteSpace("a refusal says what is wrong");
        updated.Should().Be(created, "an account is refused for the same reason whether it is new or not");
        (await accountService.GetPoolAccountsAsync(pool.Id, token)).Should().ContainSingle().Which.Name.Should().Be("Existing");
    }

    [Fact]
    public async Task AnAccount_HoldsWhatWasSaidForADay_AndTheRecordsOfTheDaysAfter()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var accountService = services.GetRequiredService<BankAccountService>();
        var recordService = services.GetRequiredService<RecordService>();
        var account = await accountService.CreateAsync(pool.Id, Input("Current", balance: 3000m, balanceDate: new DateOnly(2027, 1, 26)), token);

        // The salary and the coffee are of the day the balance was said for or before it: they are in it already.
        await recordService.CreateAsync(account.Id, RecordInput(new DateOnly(2027, 1, 25), "Salary", 2400m), token);
        await recordService.CreateAsync(account.Id, RecordInput(new DateOnly(2027, 1, 26), "River Cafe", -17m), token);
        await recordService.CreateAsync(account.Id, RecordInput(new DateOnly(2027, 2, 3), "Corner Grocer", -41.20m), token);
        await recordService.CreateAsync(account.Id, RecordInput(new DateOnly(2027, 1, 28), "Rent", -900m), token);

        var standing = (await accountService.GetPoolAccountsAsync(pool.Id, token)).Single();
        standing.Should().BeEquivalentTo(new { Balance = 2058.80m, Records = 4, LastDate = (DateOnly?)new DateOnly(2027, 2, 3) });

        // The bank says 2,000.00 at the end of 3 February: the records stay as they are, and all of them are in it.
        await accountService.UpdateAsync(account.Id, Input("Current account", balance: 2000m, numberEnd: "0042", balanceDate: new DateOnly(2027, 2, 3)), token);

        var corrected = (await accountService.GetPoolAccountsAsync(pool.Id, token)).Single();
        corrected.Balance.Should().Be(2000m);
        corrected.Records.Should().Be(4);
        corrected.Should().BeEquivalentTo(new { Name = "Current account", NumberEnd = "0042", StatedBalance = 2000m, StatedOn = new DateOnly(2027, 2, 3) });

        // A record of an earlier day that is typed in late moves nothing, and one of a later day does.
        await recordService.CreateAsync(account.Id, RecordInput(new DateOnly(2027, 2, 1), "Forgotten", -5m), token);
        (await accountService.GetPoolAccountsAsync(pool.Id, token)).Single().Balance.Should().Be(2000m);

        await recordService.CreateAsync(account.Id, RecordInput(new DateOnly(2027, 2, 4), "Refund", 7m), token);
        (await accountService.GetPoolAccountsAsync(pool.Id, token)).Single().Balance.Should().Be(2007m);
    }

    [Fact]
    public async Task WhatAPoolsAccountsHeldAtTheEndOfADay_IsWorkedOutFromWhatWasSaid_ForwardsAndBackwards()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        await using var strangerServices = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var accountService = services.GetRequiredService<BankAccountService>();
        var recordService = services.GetRequiredService<RecordService>();
        var current = await accountService.CreateAsync(pool.Id, Input("Current", balance: 1000m, balanceDate: new DateOnly(2027, 1, 31)), token);
        var card = await accountService.CreateAsync(pool.Id, Input("Card", balance: -200m, balanceDate: new DateOnly(2027, 1, 31)), token);

        await recordService.CreateAsync(current.Id, RecordInput(new DateOnly(2027, 1, 20), "Corner Grocer", -30m), token);
        await recordService.CreateAsync(current.Id, RecordInput(new DateOnly(2027, 2, 5), "Salary", 500m), token);
        await recordService.CreateAsync(card.Id, RecordInput(new DateOnly(2027, 2, 10), "Hill Bookshop", -20m), token);
        await recordService.CreateAsync(card.Id, RecordInput(new DateOnly(2027, 3, 2), "River Cafe", -5m), token);

        (await accountService.GetPoolHeldAsync(pool.Id, new DateOnly(2027, 1, 31), token)).Should().BeEquivalentTo(new { Currency = "GBP", Total = 800m, BankAccounts = 2, MissingRate = (string?)null });
        (await accountService.GetPoolHeldAsync(pool.Id, new DateOnly(2027, 2, 28), token))!.Total.Should().Be(1280m, "the records of February are added");
        (await accountService.GetPoolHeldAsync(pool.Id, new DateOnly(2027, 1, 15), token))!.Total.Should().Be(830m, "the shop of the 20th is taken off what was said for the 31st");
        (await strangerServices.GetRequiredService<BankAccountService>().GetPoolHeldAsync(pool.Id, new DateOnly(2027, 1, 31), token)).Should().BeNull("the pool is not shared with them");
    }

    [Fact]
    public async Task ABalanceWithNoDay_IsSaidForToday()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var before = DateOnly.FromDateTime(DateTime.Now);

        var account = await database.MadeAccountAsync(services.GetRequiredService<BankAccountService>().CreateAsync(pool.Id, new BankAccountInput { Name = "Current", Currency = "GBP", Balance = 10m }, token), token);

        account.StatedOn.Should().BeOnOrAfter(before).And.BeOnOrBefore(DateOnly.FromDateTime(DateTime.Now));
    }

    [Fact]
    public async Task AnAccountsCurrency_IsChangedOnlyWhileItHasNoRecord()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var accountService = services.GetRequiredService<BankAccountService>();
        var account = await accountService.CreateAsync(pool.Id, Input("Current"), token);

        (await accountService.UpdateAsync(account.Id, Input("Current", currency: "EUR"), token)).Should().Be(ChangeResult.Stored);
        await services.GetRequiredService<RecordService>().CreateAsync(account.Id, RecordInput(new DateOnly(2027, 1, 25), "Salary", 2400m), token);

        var refused = await accountService.UpdateAsync(account.Id, Input("Current", currency: "GBP"), token);

        refused.Outcome.Should().Be(ChangeOutcome.Refused);
        refused.Refusal.Should().Match("*keeps its currency*EUR*");
        (await accountService.GetPoolAccountsAsync(pool.Id, token)).Single().Currency.Should().Be("EUR");
    }

    [Fact]
    public async Task ADeletedAccount_TakesItsRecordsAndItsImports_AndLeavesTheOtherAccountAlone()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var pool = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        var plot = new Plot { Name = "Food", StartsOn = _january, CreatedAt = _now };
        var current = new BankAccount { Name = "Current", Currency = "GBP", CreatedAt = _now };
        var savings = new BankAccount { Name = "Savings", Currency = "GBP", CreatedAt = _now };
        var import = new StatementImport { UserId = user.Id, Reader = "Made-up Bank", RowsRead = 1, RowsNew = 1, ImportedAt = _now };
        var read = new Record { Import = import, Date = new DateOnly(2027, 1, 12), Description = "Corner Grocer", Amount = -41.20m, RowKey = new string('a', 64), Explanation = RecordExplanation.Plots, CreatedAt = _now };
        read.Shares.Add(new RecordShare { Plot = plot });
        pool.Plots.Add(plot);
        current.Imports.Add(import);
        current.Records.Add(read);
        current.Records.Add(new Record { Date = new DateOnly(2027, 1, 25), Description = "Salary", Amount = 2400m, Explanation = RecordExplanation.Income, CreatedAt = _now });
        savings.Records.Add(new Record { Date = new DateOnly(2027, 1, 26), Description = "Put by", Amount = 300m, Explanation = RecordExplanation.Transfer, CreatedAt = _now });
        pool.BankAccounts.Add(current);
        pool.BankAccounts.Add(savings);

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        (await services.GetRequiredService<PoolService>().GetDeletionCountsAsync(pool.Id, token)).Should().Be(new DeletionCounts(1, 0, 0, 2, 3));

        await services.GetRequiredService<BankAccountService>().DeleteAsync(current.Id, token);

        await using var check = database.CreateContext();
        (await check.BankAccounts.Where(account => account.PoolId == pool.Id).Select(account => account.Name).ToListAsync(token)).Should().Equal("Savings");
        (await check.Records.Where(record => record.BankAccount!.PoolId == pool.Id).Select(record => record.Description).ToListAsync(token)).Should().Equal("Put by");
        (await check.StatementImports.AnyAsync(row => row.Id == import.Id, token)).Should().BeFalse();
        (await check.RecordShares.AnyAsync(share => share.PlotId == plot.Id, token)).Should().BeFalse();
        (await check.Plots.AnyAsync(row => row.Id == plot.Id, token)).Should().BeTrue();
        (await services.GetRequiredService<PoolService>().GetDeletionCountsAsync(pool.Id, token)).Should().Be(new DeletionCounts(1, 0, 0, 1, 1));
    }

    [Fact]
    public async Task AnAccount_IsSeenByThePoolsMembers_ChangedByItsEditors_AndNothingToAStranger()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (editorServices, editor) = await database.CreateServicesForNewUserAsync(token);
        await using var editorDisposal = editorServices;
        var (viewerServices, viewer) = await database.CreateServicesForNewUserAsync(token);
        await using var viewerDisposal = viewerServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var account = new BankAccount { Name = "Current", Currency = "GBP", StatedBalance = 100m, CreatedAt = _now };
        var pool = new Pool { OwnerId = owner.Id, Name = "Shared", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.BankAccounts.Add(account);
        pool.Members.Add(new PoolMember { UserId = editor.Id, Role = PoolRole.Editor, AddedAt = _now });
        pool.Members.Add(new PoolMember { UserId = viewer.Id, Role = PoolRole.Viewer, AddedAt = _now });

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        var editorAccounts = editorServices.GetRequiredService<BankAccountService>();
        var viewerAccounts = viewerServices.GetRequiredService<BankAccountService>();
        var strangerAccounts = strangerServices.GetRequiredService<BankAccountService>();

        (await editorAccounts.UpdateAsync(account.Id, Input("The current account", balance: 150m), token)).Should().Be(ChangeResult.Stored);
        (await editorAccounts.CreateAsync(pool.Id, Input("Savings"), token)).MadeId.Should().NotBeNull();

        (await viewerAccounts.UpdateAsync(account.Id, Input("Viewed", balance: 1m), token)).Should().Be(ChangeResult.Gone);
        (await viewerAccounts.DeleteAsync(account.Id, token)).Should().Be(ChangeResult.Gone);
        (await viewerAccounts.CreateAsync(pool.Id, Input("A viewer's"), token)).Should().Be(ChangeResult.Gone);

        (await strangerAccounts.UpdateAsync(account.Id, Input("A stranger's", balance: 1m), token)).Should().Be(ChangeResult.Gone);
        (await strangerAccounts.DeleteAsync(account.Id, token)).Should().Be(ChangeResult.Gone);
        (await strangerAccounts.CreateAsync(pool.Id, Input("A stranger's"), token)).Should().Be(ChangeResult.Gone);
        (await strangerAccounts.GetPoolAccountsAsync(pool.Id, token)).Should().BeEmpty();

        var forViewer = await viewerAccounts.GetPoolAccountsAsync(pool.Id, token);
        forViewer.Select(account => account.Name).Should().Equal("The current account", "Savings");
        forViewer[0].Balance.Should().Be(150m);
    }

    // A record is an amount in its account's currency. A change of the currency asks whether the account has
    // a record under the lock a record is added under: it waits for the one being added, and is refused (D55).
    [Fact]
    public async Task AChangeOfCurrency_WaitsForTheRecordBeingAdded_AndIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var pool = await otherWindow.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var otherAccounts = otherWindow.GetRequiredService<BankAccountService>();
        var account = await otherAccounts.CreateAsync(pool.Id, Input("Current"), token);

        Task<ChangeResult>? change = null;
        var meanwhile = new BeforeCommand(BeforeCommand.InsertsInto("Records"), async () =>
        {
            change = otherAccounts.UpdateAsync(account.Id, Input("Current", currency: "JPY"), token);
            await database.WaitUntilBlockedAsync(change, token);

            change.IsCompleted.Should().BeFalse("the change waits for the account's row, which the record being added holds");
        });
        await using var services = database.CreateServicesFor(user, meanwhile);

        var added = await services.GetRequiredService<RecordService>().CreateAsync(account.Id, RecordInput(new DateOnly(2027, 1, 25), "Salary", 2400.55m), token);
        var changed = await change!;

        added.IsStored.Should().BeTrue();
        changed.Outcome.Should().Be(ChangeOutcome.Refused);
        changed.Refusal.Should().Match("*keeps its currency*GBP*");
        (await otherAccounts.GetPoolAccountsAsync(pool.Id, token)).Single().Currency.Should().Be("GBP");
    }

    // The other way round: a record that is added while the currency changes waits for the change, and is
    // then an amount in the currency the account has by then.
    [Fact]
    public async Task ARecordAddedWhileTheCurrencyChanges_WaitsForIt_AndIsAnAmountInTheNewCurrency()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var pool = await otherWindow.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var account = await otherWindow.GetRequiredService<BankAccountService>().CreateAsync(pool.Id, Input("Current"), token);
        var otherRecords = otherWindow.GetRequiredService<RecordService>();

        Task<ChangeResult>? adding = null;
        var meanwhile = new BeforeCommand(BeforeCommand.Updates("BankAccounts"), async () =>
        {
            adding = otherRecords.CreateAsync(account.Id, RecordInput(new DateOnly(2027, 1, 25), "Salary", 2400.55m), token);
            await database.WaitUntilBlockedAsync(adding, token);

            adding.IsCompleted.Should().BeFalse("the record waits for the account's row, which the change holds");
        });
        await using var services = database.CreateServicesFor(user, meanwhile);

        var changed = await services.GetRequiredService<BankAccountService>().UpdateAsync(account.Id, Input("Current", currency: "JPY"), token);
        var added = await database.MadeRecordAsync(adding!, token);

        changed.Should().Be(ChangeResult.Stored);
        added.Amount.Should().Be(2401m, "the yen has no smaller unit, and the account is in yen by then");
    }

    // A deletion takes the account's row first, as whatever changes a record of it does, and the records
    // then. Taken the other way round, it would hold the records while it waits for the account, and the
    // change that holds the account would wait for its record: the database ends one of the two with an
    // error (D55).
    [Fact]
    public async Task ADeletion_WaitsForTheRecordBeingChanged_AndBothAreDone()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var pool = await otherWindow.GetRequiredService<PoolService>().CreateAsync("Home", "GBP", token);
        var otherAccounts = otherWindow.GetRequiredService<BankAccountService>();
        var account = await otherAccounts.CreateAsync(pool.Id, Input("Current"), token);
        var record = await otherWindow.GetRequiredService<RecordService>().CreateAsync(account.Id, RecordInput(new DateOnly(2027, 1, 25), "Salary", 2400m), token);

        Task<ChangeResult>? deletion = null;
        var meanwhile = new BeforeCommand(BeforeCommand.Updates("Records"), async () =>
        {
            deletion = otherAccounts.DeleteAsync(account.Id, token);
            await database.WaitUntilBlockedAsync(deletion, token);

            deletion.IsCompleted.Should().BeFalse("the deletion waits for the account's row, which the change of its record holds");
        });
        await using var services = database.CreateServicesFor(user, meanwhile);

        var changed = await services.GetRequiredService<RecordService>().UpdateAsync(record.Id, RecordInput(new DateOnly(2027, 1, 25), "Salary", 2450m), token);
        var deleted = await deletion!;

        changed.Should().Be(ChangeResult.Stored);
        deleted.Should().Be(ChangeResult.Stored);
        (await otherAccounts.GetPoolAccountsAsync(pool.Id, token)).Should().BeEmpty();

        await using var context = database.CreateContext();

        (await context.Records.AnyAsync(stored => stored.Id == record.MadeId, token)).Should().BeFalse("the record went with its account");
    }

    private static BankAccountInput Input(string name, decimal balance = 0m, string currency = "GBP", string? numberEnd = null, DateOnly? balanceDate = null) =>
        new() { Name = name, Currency = currency, NumberEnd = numberEnd, Balance = balance, BalanceDate = balanceDate ?? _yearEnd };

    private static RecordInput RecordInput(DateOnly date, string description, decimal amount) =>
        new() { Date = date, Description = description, Amount = amount };
}