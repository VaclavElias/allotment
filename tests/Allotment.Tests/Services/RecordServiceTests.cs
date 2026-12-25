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
        services.GetRequiredService<ChangeNotifier>().Changed += change => changes += change == DataChange.Records ? 1 : 0;

        var salary = (await recordService.CreateAsync(account.Id, Input(new DateOnly(2027, 1, 25), "  Salary  ", 2400.005m, "  January's  "), token))!;
        var shop = (await recordService.CreateAsync(account.Id, Input(new DateOnly(2027, 1, 12), "Corner Grocer", -41.2m, "   "), token))!;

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
    public async Task WhatCannotBeStored_IsRefused(string description, double amount)
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, "GBP", token);
        var recordService = services.GetRequiredService<RecordService>();
        var existing = (await recordService.CreateAsync(account.Id, Input(new DateOnly(2027, 1, 12), "Existing", -5m), token))!;
        var input = Input(new DateOnly(2027, 1, 13), description, (decimal)amount);

        var create = () => recordService.CreateAsync(account.Id, input, token);
        var update = () => recordService.UpdateAsync(existing.Id, input, token);
        var note = () => recordService.SetNoteAsync(existing.Id, new string('n', Record.NoteMaxLength + 1), token);

        await create.Should().ThrowAsync<ArgumentException>();
        await update.Should().ThrowAsync<ArgumentException>();
        await note.Should().ThrowAsync<ArgumentException>();
        (await recordService.GetPoolRecordsAsync(account.PoolId, _january, token)).Should().ContainSingle().Which.Should().BeEquivalentTo(new { Description = "Existing", Amount = -5m, Note = (string?)null });
    }

    [Fact]
    public async Task TheRecordsOfAMonth_AreThoseOfEveryAccountOfThePool_TheNewestFirst()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var current = await NewAccountAsync(services, "GBP", token);
        var accountService = services.GetRequiredService<BankAccountService>();
        var savings = (await accountService.CreateAsync(current.PoolId, new AccountInput { Name = "Savings", Currency = "GBP" }, token))!;
        var elsewhere = await NewAccountAsync(services, "EUR", token);
        var recordService = services.GetRequiredService<RecordService>();

        await recordService.CreateAsync(current.Id, Input(new DateOnly(2027, 1, 12), "Corner Grocer", -41.20m), token);
        await recordService.CreateAsync(current.Id, Input(new DateOnly(2027, 1, 31), "Rent", -900m), token);
        await recordService.CreateAsync(savings.Id, Input(new DateOnly(2027, 1, 12), "Put by", 300m), token);
        await recordService.CreateAsync(current.Id, Input(new DateOnly(2026, 12, 31), "The year before", -1m), token);
        await recordService.CreateAsync(current.Id, Input(new DateOnly(2027, 2, 1), "The month after", -2m), token);
        await recordService.CreateAsync(elsewhere.Id, Input(new DateOnly(2027, 1, 12), "Another pool's", -3m), token);

        var records = await recordService.GetPoolRecordsAsync(current.PoolId, _january, token);

        records.Select(record => record.Description).Should().Equal("Rent", "Put by", "Corner Grocer");
        records.Select(record => record.Account!.Name).Should().Equal("Current", "Savings", "Current");
        (await recordService.GetPoolRecordsAsync(current.PoolId, new Month(2027, 3), token)).Should().BeEmpty();
    }

    [Fact]
    public async Task ARecordTypedByHand_IsChanged_AndStartsAgainWhenMoneyOutBecomesMoneyIn()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, "GBP", token);
        var recordService = services.GetRequiredService<RecordService>();
        var record = (await recordService.CreateAsync(account.Id, Input(new DateOnly(2027, 1, 12), "Corner Grocer", -41.20m), token))!;

        await recordService.UpdateAsync(record.Id, Input(new DateOnly(2027, 1, 14), " A refund ", 12.5m, "Came back"), token);

        var refund = (await recordService.GetPoolRecordsAsync(account.PoolId, _january, token)).Single();
        refund.Should().BeEquivalentTo(new { Date = new DateOnly(2027, 1, 14), Description = "A refund", Amount = 12.50m, Note = "Came back", Explanation = RecordExplanation.Income });

        await recordService.UpdateAsync(record.Id, Input(new DateOnly(2027, 1, 14), "A refund", -12.5m), token);
        await recordService.SetNoteAsync(record.Id, "  Went out after all  ", token);

        var spent = (await recordService.GetPoolRecordsAsync(account.PoolId, _january, token)).Single();
        spent.Should().BeEquivalentTo(new { Amount = -12.50m, Note = "Went out after all", Explanation = RecordExplanation.None });

        await recordService.SetNotesAsync([record.Id, record.Id + 100000], "  The same for several  ", token);
        (await recordService.GetPoolRecordsAsync(account.PoolId, _january, token)).Single().Note.Should().Be("The same for several");

        await recordService.SetNoteAsync(record.Id, " ", token);
        await recordService.DeleteAsync(record.Id + 100000, token);
        (await recordService.GetPoolRecordsAsync(account.PoolId, _january, token)).Single().Note.Should().BeNull();

        await recordService.DeleteAsync(record.Id, token);
        (await recordService.GetPoolRecordsAsync(account.PoolId, _january, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task ARecordReadFromAStatement_KeepsWhatTheBankSaid_AndTakesANote()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var pool = new Pool { OwnerId = user.Id, Name = "Home", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        var line = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Rent", Amount = 900m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 28), IntervalMonths = 1, CreatedAt = _now };
        var account = new Account { Name = "Current", Currency = "GBP", CreatedAt = _now };
        var read = new Record { Date = new DateOnly(2027, 1, 28), Description = "RIVER LETTINGS", BankType = "DD", Amount = -900m, Balance = 1458.80m, RowKey = new string('b', 64), Explanation = RecordExplanation.Line, Line = line, CreatedAt = _now };
        pool.Lines.Add(line);
        account.Records.Add(read);
        pool.Accounts.Add(account);

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        var recordService = services.GetRequiredService<RecordService>();

        await recordService.UpdateAsync(read.Id, Input(new DateOnly(2027, 1, 29), "Changed", -1m, "Changed"), token);
        await recordService.SetNoteAsync(read.Id, "The rent of January", token);

        var record = (await recordService.GetPoolRecordsAsync(pool.Id, _january, token)).Single();
        record.Should().BeEquivalentTo(new { Date = new DateOnly(2027, 1, 28), Description = "RIVER LETTINGS", BankType = "DD", Amount = -900m, Balance = (decimal?)1458.80m, Note = "The rent of January", Explanation = RecordExplanation.Line });
        record.Line!.Name.Should().Be("Rent");

        await recordService.DeleteAsync(read.Id, token);
        (await recordService.GetPoolRecordsAsync(pool.Id, _january, token)).Should().BeEmpty();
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
        var account = new Account { Name = "Current", Currency = "GBP", CreatedAt = _now };
        var pool = new Pool { OwnerId = owner.Id, Name = "Shared", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        account.Records.Add(record);
        pool.Accounts.Add(account);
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
        (await editorRecords.CreateAsync(account.Id, Input(new DateOnly(2027, 1, 25), "Salary", 2400m), token)).Should().NotBeNull();

        await viewerRecords.UpdateAsync(record.Id, changed, token);
        await viewerRecords.SetNoteAsync(record.Id, "A viewer's", token);
        await viewerRecords.SetNotesAsync([record.Id], "A viewer's", token);
        await viewerRecords.DeleteAsync(record.Id, token);
        (await viewerRecords.CreateAsync(account.Id, changed, token)).Should().BeNull();

        await strangerRecords.UpdateAsync(record.Id, changed, token);
        await strangerRecords.SetNoteAsync(record.Id, "A stranger's", token);
        await strangerRecords.DeleteAsync(record.Id, token);
        (await strangerRecords.CreateAsync(account.Id, changed, token)).Should().BeNull();
        (await strangerRecords.GetPoolRecordsAsync(pool.Id, _january, token)).Should().BeEmpty();

        var forViewer = await viewerRecords.GetPoolRecordsAsync(pool.Id, _january, token);
        forViewer.Select(row => row.Description).Should().Equal("Salary", "The corner grocer");
        forViewer.Should().OnlyContain(row => row.Note == null);
    }

    private static async Task<Account> NewAccountAsync(IServiceProvider services, string currency, CancellationToken token)
    {
        var pool = await services.GetRequiredService<PoolService>().CreateAsync("Home", currency, token);

        return (await services.GetRequiredService<BankAccountService>().CreateAsync(pool.Id, new AccountInput { Name = "Current", Currency = currency }, token))!;
    }

    private static RecordInput Input(DateOnly date, string description, decimal amount, string? note = null) =>
        new() { Date = date, Description = description, Amount = amount, Note = note };
}