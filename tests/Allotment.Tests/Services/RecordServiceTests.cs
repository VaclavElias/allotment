namespace Allotment.Tests.Services;

public class RecordServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public async Task ARecordTypedByHand_IsIncomeWhenItIsMoneyIn_AndNotExplainedWhenItIsMoneyOut()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, "GBP", token);
        var recordService = services.GetRequiredService<RecordService>();
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Records) ? 1 : 0;

        var salary = await database.MadeRecordAsync(recordService.CreateAsync(account.Id, Input(new DateOnly(2027, 1, 25), "  Salary  ", 2400.005m, "  January's  "), token), token);
        var shop = await database.MadeRecordAsync(recordService.CreateAsync(account.Id, Input(new DateOnly(2027, 1, 12), "Corner Grocer", -41.2m, "   "), token), token);

        salary.Should().BeEquivalentTo(new { Description = "Salary", Amount = 2400.01m, Note = "January's", Explanation = RecordExplanation.Income });
        shop.Should().BeEquivalentTo(new { Amount = -41.20m, Note = (string?)null, Explanation = RecordExplanation.None });
        salary.RowKey.Should().BeNull("a record typed by hand was read from no statement");
        salary.ImportId.Should().BeNull();
        changes.Should().Be(2);
    }

    [Theory]
    [InlineData("", 10)]
    [InlineData("   ", 10)]
    [InlineData("Nothing", 0)]
    [InlineData("Less than a penny", 0.004)]
    public async Task WhatCannotBeStored_IsRefusedWithASentence_AndTellsNobody(string description, double amount)
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, "GBP", token);
        var recordService = services.GetRequiredService<RecordService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var existing = TestChanges.MadeIdOf(await recordService.CreateAsync(account.Id, Input(new DateOnly(2027, 1, 12), "Existing", -5m), token));
        var input = Input(new DateOnly(2027, 1, 13), description, (decimal)amount);
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += _ => changes++;

        var created = await recordService.CreateAsync(account.Id, input, token);
        var updated = await recordService.UpdateAsync(existing, input, token);
        var noted = await recordService.SetNoteAsync(existing, new string('n', Record.NoteMaxLength + 1), token);

        created.Outcome.Should().Be(ChangeOutcome.Refused);
        created.Refusal.Should().Be(input.Refusal("GBP"), "the sentence is the one the input says of itself");
        updated.Should().Be(created);
        noted.Refusal.Should().Match("*note*500*");
        changes.Should().Be(0);
        (await recordQueries.GetPoolRecordsAsync(account.PoolId, new RecordFilter { Month = _january }, token)).Should().ContainSingle().Which.Should().BeEquivalentTo(new { Description = "Existing", Amount = -5m, Note = (string?)null });
    }

    [Fact]
    public async Task TheRecordsOfAMonth_AreThoseOfEveryAccountOfThePool_TheNewestFirst()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var current = await NewAccountAsync(services, "GBP", token);
        var accountService = services.GetRequiredService<BankAccountService>();
        var savings = await accountService.CreateAsync(current.PoolId, new BankAccountInput { Name = "Savings", Currency = "GBP" }, token);
        var elsewhere = await NewAccountAsync(services, "EUR", token);
        var recordService = services.GetRequiredService<RecordService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();

        await recordService.CreateAsync(current.Id, Input(new DateOnly(2027, 1, 12), "Corner Grocer", -41.20m), token);
        await recordService.CreateAsync(current.Id, Input(new DateOnly(2027, 1, 31), "Rent", -900m), token);
        await recordService.CreateAsync(savings.Id, Input(new DateOnly(2027, 1, 12), "Put by", 300m), token);
        await recordService.CreateAsync(current.Id, Input(new DateOnly(2026, 12, 31), "The year before", -1m), token);
        await recordService.CreateAsync(current.Id, Input(new DateOnly(2027, 2, 1), "The month after", -2m), token);
        await recordService.CreateAsync(elsewhere.Id, Input(new DateOnly(2027, 1, 12), "Another pool's", -3m), token);

        var records = await recordQueries.GetPoolRecordsAsync(current.PoolId, new RecordFilter { Month = _january }, token);

        records.Select(record => record.Description).Should().Equal("Rent", "Put by", "Corner Grocer");
        records.Select(record => record.BankAccountName).Should().Equal("Current", "Savings", "Current");
        records.Select(record => (record.BankAccountId, record.PoolId, record.Currency)).Should().Equal((current.Id, current.PoolId, "GBP"), (savings.Id, current.PoolId, "GBP"), (current.Id, current.PoolId, "GBP"));
        (await recordQueries.GetPoolRecordsAsync(current.PoolId, new RecordFilter { Month = new Month(2027, 3) }, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task ARecordTypedByHand_IsChanged_AndStartsAgainWhenMoneyOutBecomesMoneyIn()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, "GBP", token);
        var recordService = services.GetRequiredService<RecordService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();
        var record = await database.MadeRecordAsync(recordService.CreateAsync(account.Id, Input(new DateOnly(2027, 1, 12), "Corner Grocer", -41.20m), token), token);
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += _ => changes++;

        (await recordService.UpdateAsync(record.Id, Input(new DateOnly(2027, 1, 14), " A refund ", 12.5m, "Came back"), token)).Should().Be(ChangeResult.Stored);
        (await recordService.UpdateAsync(record.Id, Input(new DateOnly(2027, 1, 14), "A refund", 12.5m, " Came back "), token)).Should().Be(ChangeResult.Unchanged, "what is typed again as it is, is not written");
        changes.Should().Be(1);

        var refund = (await recordQueries.GetPoolRecordsAsync(account.PoolId, new RecordFilter { Month = _january }, token)).Single();
        refund.Should().BeEquivalentTo(new { Date = new DateOnly(2027, 1, 14), Description = "A refund", Amount = 12.50m, Note = "Came back", Explanation = RecordExplanation.Income });

        await recordService.UpdateAsync(record.Id, Input(new DateOnly(2027, 1, 14), "A refund", -12.5m), token);
        await recordService.SetNoteAsync(record.Id, "  Went out after all  ", token);

        var spent = (await recordQueries.GetPoolRecordsAsync(account.PoolId, new RecordFilter { Month = _january }, token)).Single();
        spent.Should().BeEquivalentTo(new { Amount = -12.50m, Note = "Went out after all", Explanation = RecordExplanation.None });

        (await recordService.SetNotesAsync([record.Id, record.Id + 100000], "  The same for several  ", token)).Should().BeEquivalentTo(new { Outcome = ChangeOutcome.Stored, Changed = 1, Left = 1 });
        (await recordQueries.GetPoolRecordsAsync(account.PoolId, new RecordFilter { Month = _january }, token)).Single().Note.Should().Be("The same for several");

        changes = 0;
        (await recordService.SetNoteAsync(record.Id, "The same for several", token)).Should().Be(ChangeResult.Unchanged);
        (await recordService.SetNoteAsync(record.Id + 100000, "For nobody", token)).Outcome.Should().Be(ChangeOutcome.Gone);
        changes.Should().Be(0, "a note that is there already, and one for a record that is not, tell nobody");

        await recordService.SetNoteAsync(record.Id, " ", token);
        (await recordService.DeleteAsync(record.Id + 100000, token)).Should().Be(ChangeResult.Gone);
        (await recordQueries.GetPoolRecordsAsync(account.PoolId, new RecordFilter { Month = _january }, token)).Single().Note.Should().BeNull();

        (await recordService.DeleteAsync(record.Id, token)).Should().Be(ChangeResult.Stored);
        (await recordQueries.GetPoolRecordsAsync(account.PoolId, new RecordFilter { Month = _january }, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task ARecordWhoseAmountTurns_LeavesTheLineItPaid_AndKeepsItsPlotsAndATransfer()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var plot = new Plot { Name = "Home", StartsOn = _january, CreatedAt = _now };
        var rent = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Rent", Amount = 900m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 28), IntervalMonths = 1, CreatedAt = _now };
        rent.Shares.Add(new PlannedLineShare { Plot = plot });
        var account = new BankAccount { Name = "Current", Currency = "GBP", CreatedAt = _now };
        var paysRent = new Record { Date = new DateOnly(2027, 1, 28), Description = "Rent", Amount = -900m, Explanation = RecordExplanation.Line, Line = rent, CreatedAt = _now };
        var toPlot = new Record { Date = new DateOnly(2027, 1, 12), Description = "Paint", Amount = -30m, Explanation = RecordExplanation.Plots, CreatedAt = _now };
        toPlot.Shares.Add(new RecordShare { Plot = plot });
        var moved = new Record { Date = new DateOnly(2027, 1, 13), Description = "To savings", Amount = -100m, Explanation = RecordExplanation.Transfer, CreatedAt = _now };
        var pool = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.Add(plot);
        pool.Lines.Add(rent);
        account.Records.AddRange([paysRent, toPlot, moved]);
        pool.BankAccounts.Add(account);

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        var recordService = services.GetRequiredService<RecordService>();

        // Each amount turns from money out to money in.
        await recordService.UpdateAsync(paysRent.Id, Input(paysRent.Date, "Rent", 900m), token);
        await recordService.UpdateAsync(toPlot.Id, Input(toPlot.Date, "Paint", 30m), token);
        await recordService.UpdateAsync(moved.Id, Input(moved.Date, "To savings", 100m), token);

        var records = (await services.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(pool.Id, new RecordFilter { Month = _january }, token)).ToDictionary(record => record.Description);

        records["Rent"].Should().BeEquivalentTo(new { Explanation = RecordExplanation.Income, Line = (RecordLine?)null }, "a commitment is the line of money out, so money in starts again as income (D67)");
        records["Paint"].Explanation.Should().Be(RecordExplanation.Plots, "a refund is given to plots as well as a payment");
        records["Paint"].Shares.Should().ContainSingle();
        records["To savings"].Explanation.Should().Be(RecordExplanation.Transfer);
    }

    [Fact]
    public async Task ARecordReadFromAStatement_KeepsWhatTheBankSaid_AndTakesANote()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var pool = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        var line = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Rent", Amount = 900m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 28), IntervalMonths = 1, CreatedAt = _now };
        var account = new BankAccount { Name = "Current", Currency = "GBP", CreatedAt = _now };
        var read = new Record { Date = new DateOnly(2027, 1, 28), Description = "RIVER LETTINGS", BankType = "DD", Amount = -900m, Balance = 1458.80m, RowKey = new string('b', 64), Explanation = RecordExplanation.Line, Line = line, CreatedAt = _now };
        pool.Lines.Add(line);
        account.Records.Add(read);
        pool.BankAccounts.Add(account);

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        var recordService = services.GetRequiredService<RecordService>();
        var recordQueries = services.GetRequiredService<RecordQueries>();

        (await recordService.UpdateAsync(read.Id, Input(new DateOnly(2027, 1, 29), "Changed", -1m, "Changed"), token)).Refusal.Should().Match("*the bank's*only a note*");
        (await recordService.SetNoteAsync(read.Id, "The rent of January", token)).Should().Be(ChangeResult.Stored);

        var record = (await recordQueries.GetPoolRecordsAsync(pool.Id, new RecordFilter { Month = _january }, token)).Single();
        record.Should().BeEquivalentTo(new { Date = new DateOnly(2027, 1, 28), Description = "RIVER LETTINGS", Amount = -900m, Note = "The rent of January", Explanation = RecordExplanation.Line, IsFromStatement = true });
        record.Line!.Name.Should().Be("Rent");

        await using (var context = database.CreateContext())
        {
            var stored = await context.Records.AsNoTracking().SingleAsync(found => found.Id == read.Id, token);

            stored.Should().BeEquivalentTo(new { BankType = "DD", Balance = (decimal?)1458.80m });
        }

        await recordService.DeleteAsync(read.Id, token);
        (await recordQueries.GetPoolRecordsAsync(pool.Id, new RecordFilter { Month = _january }, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task ARecord_IsSeenByThePoolsMembers_ChangedByItsEditors_AndNothingToAStranger()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (editorServices, editor) = await database.CreateServicesForNewUserAsync(token);
        await using var editorDisposal = editorServices;
        var (viewerServices, viewer) = await database.CreateServicesForNewUserAsync(token);
        await using var viewerDisposal = viewerServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var record = new Record { Date = new DateOnly(2027, 1, 12), Description = "Corner Grocer", Amount = -41.20m, CreatedAt = _now };
        var account = new BankAccount { Name = "Current", Currency = "GBP", CreatedAt = _now };
        var pool = new Pool { OwnerId = owner.Id, Name = "Shared", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        account.Records.Add(record);
        pool.BankAccounts.Add(account);
        pool.Members.Add(new PoolMember { UserId = editor.Id, Role = PoolRole.Editor, AddedAt = _now });
        pool.Members.Add(new PoolMember { UserId = viewer.Id, Role = PoolRole.Viewer, AddedAt = _now });

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        var editorRecords = editorServices.GetRequiredService<RecordService>();
        var viewerRecords = viewerServices.GetRequiredService<RecordService>();
        var strangerRecords = strangerServices.GetRequiredService<RecordService>();
        var changed = Input(new DateOnly(2027, 1, 13), "Changed", -1m);

        await editorRecords.UpdateAsync(record.Id, Input(new DateOnly(2027, 1, 12), "The corner grocer", -41.20m), token);
        (await editorRecords.CreateAsync(account.Id, Input(new DateOnly(2027, 1, 25), "Salary", 2400m), token)).IsStored.Should().BeTrue();

        (await viewerRecords.UpdateAsync(record.Id, changed, token)).Should().Be(ChangeResult.Gone);
        (await viewerRecords.SetNoteAsync(record.Id, "A viewer's", token)).Outcome.Should().Be(ChangeOutcome.Gone);
        (await viewerRecords.SetNotesAsync([record.Id], "A viewer's", token)).Outcome.Should().Be(ChangeOutcome.Gone);
        (await viewerRecords.DeleteAsync(record.Id, token)).Should().Be(ChangeResult.Gone);
        (await viewerRecords.CreateAsync(account.Id, changed, token)).Should().Be(ChangeResult.Gone);

        (await strangerRecords.UpdateAsync(record.Id, changed, token)).Should().Be(ChangeResult.Gone);
        (await strangerRecords.SetNoteAsync(record.Id, "A stranger's", token)).Outcome.Should().Be(ChangeOutcome.Gone);
        (await strangerRecords.DeleteAsync(record.Id, token)).Should().Be(ChangeResult.Gone);
        (await strangerRecords.CreateAsync(account.Id, changed, token)).Should().Be(ChangeResult.Gone);
        (await strangerServices.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(pool.Id, new RecordFilter { Month = _january }, token)).Should().BeEmpty();

        var forViewer = await viewerServices.GetRequiredService<RecordQueries>().GetPoolRecordsAsync(pool.Id, new RecordFilter { Month = _january }, token);
        forViewer.Select(row => row.Description).Should().Equal("Salary", "The corner grocer");
        forViewer.Should().OnlyContain(row => row.Note == null);
    }

    private async Task<BankAccount> NewAccountAsync(IServiceProvider services, string currency, CancellationToken token)
    {
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", currency, token);

        return await database.MadeAccountAsync(services.GetRequiredService<BankAccountService>().CreateAsync(pool.Id, new BankAccountInput { Name = "Current", Currency = currency }, token), token);
    }

    private static RecordInput Input(DateOnly date, string description, decimal amount, string? note = null) =>
        new() { Date = date, Description = description, Amount = amount, Note = note };
}