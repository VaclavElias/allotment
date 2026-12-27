using System.Text;

namespace Allotment.Tests.Services;

public class StatementImportServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private const string LloydsHeadings = "Transaction Date,Transaction Type,Sort Code,Account Number,Transaction Description,Debit Amount,Credit Amount,Balance";

    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _januaryMonth = new(2027, 1);

    // The day an account's balance is said for where a test says nothing else: before every row of the files.
    private static readonly DateOnly _yearEnd = new(2026, 12, 31);

    // The shape of Lloyds Bank's export, with a made-up account and made-up rows, the newest first.
    private static readonly string[] _januaryRows =
    [
        "14/01/2027,BP,'12-34-56,12345678,ROUND UP 0001,.66,,301.59",
        "13/01/2027,DEB,'12-34-56,12345678,CORNER GROCER,4.34,,302.25",
        "13/01/2027,BGC,'12-34-56,12345678,\"A MADE-UP INSURER, REFUND\",,10.62,306.59",
        "12/01/2027,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,295.97"
    ];

    private static readonly byte[] _january = Lloyds(_januaryRows);

    // A later export of the same account, which has the rows of the first one again under two new ones.
    private static readonly byte[] _januaryAndMore = Lloyds(
    [
        "16/01/2027,FPI,'12-34-56,12345678,SALARY,,2400.00,2692.00",
        "15/01/2027,DEB,'12-34-56,12345678,CORNER GROCER,9.59,,292.00",
        .. _januaryRows
    ]);

    // The shape of Slovenská sporiteľňa's export, which names its currency and has no balance.
    private static readonly byte[] _slovak = Encoding.UTF8.GetBytes("""
        Vlastný IBAN,Dátum splatnosti,Suma,Mena,Partner,Popis transakcie,Typ transakcie
        SK0000000000000012345678,14.01.2027,"-41,20",EUR,"Mlyn a pekáreň, s.r.o.",Odoslané inkaso,SEPA inkaso (platiteľ)
        SK0000000000000012345678,13.01.2027,"250,00",EUR,Jana Vymyslená,Prijatá platba,Prijatá SEPA platba
        SK0000000000000012345678,12.01.2027,"-18,00",EUR,Vodáreň Dolina a.s.,Trvalý príkaz,SEPA platba trvalým príkazom
        """);

    // The shape of Lloyds Bank's export of a credit card, made up: what was spent is above zero, a payment to
    // the card is below it, and the file has no balance and no number.
    private static readonly byte[] _card = Encoding.UTF8.GetBytes("""
        "Transaction Date","Transaction Cleared Date","Transaction Type","Transaction Description","Transaction Amount"
        "14/01/2027","14/01/2027","","PAYMENT RECEIVED - THAN","-120.5"
        "13/01/2027","14/01/2027","Not Available","A MADE-UP CHARITY","50"
        "11/01/2027","13/01/2027","Online/phone/mail order purchase","HILL BOOKSHOP","12.99"
        """);

    [Fact]
    public async Task WhatAFileWouldAdd_IsSaidFirst_AndNothingIsStored()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, balance: 100m, token: token);
        var importService = services.GetRequiredService<StatementImportService>();

        var preview = (await importService.GetPreviewAsync(account.Id, _january, token))!;

        preview.Should().BeEquivalentTo(new
        {
            Reader = "Lloyds Bank",
            RowsRead = 4,
            FirstDate = (DateOnly?)new DateOnly(2027, 1, 12),
            LastDate = (DateOnly?)new DateOnly(2027, 1, 14),
            Typed = 0,
            HoldsNow = 100m,
            HoldsAfter = 301.59m,
            SaysBalance = true
        });
        preview.NewRows.Select(row => row.Description).Should().Equal("RIVER CAFE", "A MADE-UP INSURER, REFUND", "CORNER GROCER", "ROUND UP 0001");

        (await importService.GetAccountImportsAsync(account.Id, token)).Should().BeEmpty();
        (await RecordsAsync(account.Id, token)).Should().BeEmpty();
        importService.ReadFiles.Should().HaveCount(3).And.Contain(file => file.StartsWith("Lloyds Bank"));
    }

    [Fact]
    public async Task AStatementsRows_BecomeRecords_TheOldestFirst_AndTheAccountHoldsWhatTheStatementSays()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var account = await NewAccountAsync(services, balance: 100m, token: token);
        var importService = services.GetRequiredService<StatementImportService>();
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += change => changes += change == DataChange.Records ? 1 : 0;

        var import = (await importService.CreateAsync(account.Id, _january, token))!;

        import.Should().BeEquivalentTo(new { AccountId = account.Id, UserId = (int?)user.Id, Reader = "Lloyds Bank", RowsRead = 4, RowsNew = 4, FirstDate = (DateOnly?)new DateOnly(2027, 1, 12), LastDate = (DateOnly?)new DateOnly(2027, 1, 14) });
        changes.Should().Be(1);

        var records = await RecordsAsync(account.Id, token);
        records.Select(record => (record.Date.Day, record.Description, record.Amount, record.BankType, record.Balance, record.Explanation)).Should().Equal(
            (12, "RIVER CAFE", -17.00m, "DEB", 295.97m, RecordExplanation.None),
            (13, "A MADE-UP INSURER, REFUND", 10.62m, "BGC", 306.59m, RecordExplanation.Income),
            (13, "CORNER GROCER", -4.34m, "DEB", 302.25m, RecordExplanation.None),
            (14, "ROUND UP 0001", -0.66m, "BP", 301.59m, RecordExplanation.None));
        records.Should().OnlyContain(record => record.ImportId == import.Id && record.RowKey!.Length == 64 && record.Note == null);

        // The four digits the statement shows are the account's, and its balance is the statement's last one.
        var standing = (await services.GetRequiredService<BankAccountService>().GetPoolAccountsAsync(account.PoolId, token)).Single();
        standing.Should().BeEquivalentTo(new { Balance = 301.59m, Records = 4 });
        standing.Should().BeEquivalentTo(new { NumberEnd = "5678", StatedBalance = 301.59m, StatedOn = new DateOnly(2027, 1, 14) });

        var listed = (await importService.GetAccountImportsAsync(account.Id, token)).Should().ContainSingle().Subject;
        listed.Should().BeEquivalentTo(new { Records = 4, import.Id, Reader = "Lloyds Bank", import.RowsRead, import.RowsNew, import.FirstDate, import.LastDate });
    }

    [Fact]
    public async Task AStatementThatOverlapsAnother_AddsOnlyWhatIsNew_AndOneReadAgainAddsNothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, token: token);
        var importService = services.GetRequiredService<StatementImportService>();
        await importService.CreateAsync(account.Id, _january, token);

        var preview = (await importService.GetPreviewAsync(account.Id, _januaryAndMore, token))!;
        preview.Should().BeEquivalentTo(new { RowsRead = 6, HoldsNow = 301.59m, HoldsAfter = 2692.00m });
        preview.NewRows.Select(row => row.Description).Should().Equal("CORNER GROCER", "SALARY");

        var second = (await importService.CreateAsync(account.Id, _januaryAndMore, token))!;
        second.Should().BeEquivalentTo(new { RowsRead = 6, RowsNew = 2 });
        (await RecordsAsync(account.Id, token)).Should().HaveCount(6);

        (await importService.GetPreviewAsync(account.Id, _januaryAndMore, token))!.NewRows.Should().BeEmpty();
        (await importService.CreateAsync(account.Id, _januaryAndMore, token)).Should().BeNull("nothing in the file is new");
        (await importService.GetAccountImportsAsync(account.Id, token)).Select(listed => listed.Records).Should().Equal(2, 4);
        (await RecordsAsync(account.Id, token)).Should().HaveCount(6);
    }

    [Fact]
    public async Task AStatementWithNoBalance_MovesWhatTheAccountHolds_ByTheRowsAfterTheDayThatWasSaidFor()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, "EUR", 500m, new DateOnly(2027, 1, 13), token: token);
        var importService = services.GetRequiredService<StatementImportService>();

        var preview = (await importService.GetPreviewAsync(account.Id, _slovak, token))!;
        preview.Should().BeEquivalentTo(new { Reader = "Slovenská sporiteľňa", RowsRead = 3, HoldsNow = 500m, HoldsAfter = 458.80m, SaysBalance = false });

        await importService.CreateAsync(account.Id, _slovak, token);

        // The rows of 12 and 13 January are in what was said for the 13th, and the one of the 14th is added to it.
        var standing = (await services.GetRequiredService<BankAccountService>().GetPoolAccountsAsync(account.PoolId, token)).Single();
        standing.Should().BeEquivalentTo(new { Balance = 458.80m, Records = 3 });
        standing.Should().BeEquivalentTo(new { NumberEnd = "5678", StatedBalance = 500m, StatedOn = new DateOnly(2027, 1, 13) });
        (await RecordsAsync(account.Id, token)).Select(record => record.Description).Should().Equal(
            "Vodáreň Dolina a.s. - Trvalý príkaz", "Jana Vymyslená - Prijatá platba", "Mlyn a pekáreň, s.r.o. - Odoslané inkaso");
    }

    [Fact]
    public async Task ACreditCardsStatement_TakesWhatWasSpentOutOfTheCard_AndPutsWhatWasPaidIntoIt()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var card = await NewAccountAsync(services, balance: -100m, numberEnd: "4321", token: token);
        var importService = services.GetRequiredService<StatementImportService>();

        var preview = (await importService.GetPreviewAsync(card.Id, _card, token))!;
        preview.Should().BeEquivalentTo(new { Reader = "Lloyds Bank", RowsRead = 3, HoldsNow = -100m, HoldsAfter = -42.49m, SaysBalance = false });

        await importService.CreateAsync(card.Id, _card, token);
        await importService.CreateAsync(card.Id, _card, token);

        // The file names no card, so the account keeps the number it was given, and a file read again adds nothing.
        var standing = (await services.GetRequiredService<BankAccountService>().GetPoolAccountsAsync(card.PoolId, token)).Single();
        standing.Should().BeEquivalentTo(new { Balance = -42.49m, Records = 3 });
        standing.NumberEnd.Should().Be("4321");
        (await RecordsAsync(card.Id, token)).Should().BeEquivalentTo(
            [
                new { Date = new DateOnly(2027, 1, 11), Description = "HILL BOOKSHOP", Amount = -12.99m, Explanation = RecordExplanation.None },
                new { Date = new DateOnly(2027, 1, 13), Description = "A MADE-UP CHARITY", Amount = -50m, Explanation = RecordExplanation.None },
                new { Date = new DateOnly(2027, 1, 14), Description = "PAYMENT RECEIVED - THAN", Amount = 120.5m, Explanation = RecordExplanation.Income }
            ],
            options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task ARecordTypedByHand_TakesItsRow_KeepsWhatWasTypedAsItsNote_AndIsNotAddedTwice()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, balance: 312.97m, token: token);
        var recordService = services.GetRequiredService<RecordService>();
        var importService = services.GetRequiredService<StatementImportService>();

        var coffee = (await recordService.CreateAsync(account.Id, new RecordInput { Date = new DateOnly(2027, 1, 10), Description = "Coffee by the river", Amount = -17m, Note = "With a friend" }, token))!;
        var groceries = (await recordService.CreateAsync(account.Id, new RecordInput { Date = new DateOnly(2027, 1, 13), Description = "corner grocer", Amount = -4.34m }, token))!;
        var cash = (await recordService.CreateAsync(account.Id, new RecordInput { Date = new DateOnly(2027, 1, 13), Description = "Cash taken out", Amount = -99m }, token))!;

        var preview = (await importService.GetPreviewAsync(account.Id, _january, token))!;
        preview.Should().BeEquivalentTo(new { RowsRead = 4, Typed = 2, HoldsNow = 192.63m, HoldsAfter = 301.59m });
        preview.NewRows.Should().HaveCount(4);

        var import = (await importService.CreateAsync(account.Id, _january, token))!;
        import.RowsNew.Should().Be(4);

        var records = await RecordsAsync(account.Id, token);
        records.Should().HaveCount(5);
        records.Single(record => record.Id == coffee.Id).Should().BeEquivalentTo(
            new { Date = new DateOnly(2027, 1, 12), Description = "RIVER CAFE", Amount = -17m, BankType = "DEB", Balance = 295.97m, Note = "Coffee by the river: With a friend", ImportId = (int?)import.Id });
        records.Single(record => record.Id == groceries.Id).Should().BeEquivalentTo(new { Description = "CORNER GROCER", Note = (string?)null, ImportId = (int?)import.Id });
        records.Single(record => record.Id == cash.Id).Should().BeEquivalentTo(new { Description = "Cash taken out", ImportId = (int?)null, RowKey = (string?)null });

        // Taken back, the import goes with its records, those that were typed first among them.
        await importService.DeleteAsync(import.Id, token);

        (await RecordsAsync(account.Id, token)).Select(record => record.Description).Should().Equal("Cash taken out");
        (await importService.GetAccountImportsAsync(account.Id, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task AnImportTakenBack_LeavesTheOthersRecords_AndItsFileIsNewAgain()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, token: token);
        var importService = services.GetRequiredService<StatementImportService>();
        var first = (await importService.CreateAsync(account.Id, _january, token))!;
        var second = (await importService.CreateAsync(account.Id, _januaryAndMore, token))!;
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += change => changes += change == DataChange.Records ? 1 : 0;

        // A record deleted on its own is no longer the import's, and its row is new again.
        var cafe = (await RecordsAsync(account.Id, token)).Single(record => record.Description == "RIVER CAFE");
        await services.GetRequiredService<RecordService>().DeleteAsync(cafe.Id, token);
        (await importService.GetAccountImportsAsync(account.Id, token)).Single(listed => listed.Id == first.Id).Records.Should().Be(3);
        (await importService.GetPreviewAsync(account.Id, _january, token))!.NewRows.Select(row => row.Description).Should().Equal("RIVER CAFE");

        await importService.DeleteAsync(first.Id, token);

        changes.Should().Be(2);
        (await RecordsAsync(account.Id, token)).Select(record => record.Description).Should().Equal("CORNER GROCER", "SALARY");
        (await importService.GetAccountImportsAsync(account.Id, token)).Should().ContainSingle().Which.Id.Should().Be(second.Id);
        (await importService.GetPreviewAsync(account.Id, _january, token))!.NewRows.Should().HaveCount(4);
    }

    [Fact]
    public async Task AFileThatIsNotRead_IsRefused_WithTheReason_AndNothingIsStored()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var pounds = await NewAccountAsync(services, token: token);
        var otherDigits = await NewAccountAsync(services, numberEnd: "0042", token: token);
        var importService = services.GetRequiredService<StatementImportService>();
        var tooManyRows = Lloyds([.. Enumerable.Range(0, StatementImportService.MaxRows + 1).Select(index => $"12/01/2027,DEB,'12-34-56,12345678,ROW {index},1.00,,{index}.00")]);

        (int AccountId, byte[] File, string Reason)[] refused =
        [
            (pounds.Id, Encoding.UTF8.GetBytes("Title,Notes\nPaint,then varnish"), "*not a statement file that is read here*Lloyds Bank*"),
            (pounds.Id, Lloyds(["12/13/2027,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,295.97"]), "*Row 2*"),
            (otherDigits.Id, _january, "*ends in 5678*ends in 0042*"),
            (pounds.Id, _slovak, "*in EUR*keeps GBP*"),
            (pounds.Id, new byte[StatementImportService.MaxFileBytes + 1], "*larger than 5 MB*"),
            (pounds.Id, tooManyRows, "*20,001 rows*at most 20,000*")
        ];

        foreach (var (accountId, file, reason) in refused)
        {
            var preview = () => importService.GetPreviewAsync(accountId, file, token);
            var create = () => importService.CreateAsync(accountId, file, token);

            (await preview.Should().ThrowAsync<StatementRefusedException>()).WithMessage(reason);
            (await create.Should().ThrowAsync<StatementRefusedException>()).WithMessage(reason);
        }

        (await RecordsAsync(pounds.Id, token)).Should().BeEmpty();
        (await RecordsAsync(otherDigits.Id, token)).Should().BeEmpty();
        (await importService.GetAccountImportsAsync(pounds.Id, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task AStatement_IsReadByThePoolsEditors_SeenByItsMembers_AndNothingToAStranger()
    {
        var token = TestContext.Current.CancellationToken;
        var (ownerServices, owner) = await database.CreateServicesForNewUserAsync(token);
        await using var ownerDisposal = ownerServices;
        var (editorServices, editor) = await database.CreateServicesForNewUserAsync(token);
        await using var editorDisposal = editorServices;
        var (viewerServices, viewer) = await database.CreateServicesForNewUserAsync(token);
        await using var viewerDisposal = viewerServices;
        await using var strangerServices = await database.SignInNewUserAsync(token);

        var account = new Account { Name = "Current", Currency = "GBP", StatedBalance = 100m, StatedOn = _yearEnd, CreatedAt = _now };
        var pool = new Pool { OwnerId = owner.Id, Name = "Shared", Currency = "GBP", StartsOn = _januaryMonth, CreatedAt = _now };
        pool.Accounts.Add(account);
        pool.Members.Add(new PoolMember { UserId = editor.Id, Role = PoolRole.Editor, AddedAt = _now });
        pool.Members.Add(new PoolMember { UserId = viewer.Id, Role = PoolRole.Viewer, AddedAt = _now });

        await using (var context = database.CreateContext())
        {
            context.Add(pool);
            await context.SaveChangesAsync(token);
        }

        var editorImports = editorServices.GetRequiredService<StatementImportService>();
        var viewerImports = viewerServices.GetRequiredService<StatementImportService>();
        var strangerImports = strangerServices.GetRequiredService<StatementImportService>();

        var import = (await editorImports.CreateAsync(account.Id, _january, token))!;
        import.UserId.Should().Be(editor.Id);

        (await viewerImports.GetPreviewAsync(account.Id, _januaryAndMore, token)).Should().BeNull();
        (await viewerImports.CreateAsync(account.Id, _januaryAndMore, token)).Should().BeNull();
        await viewerImports.DeleteAsync(import.Id, token);
        (await viewerImports.GetAccountImportsAsync(account.Id, token)).Should().ContainSingle().Which.Records.Should().Be(4);

        (await strangerImports.GetPreviewAsync(account.Id, _januaryAndMore, token)).Should().BeNull();
        (await strangerImports.CreateAsync(account.Id, _januaryAndMore, token)).Should().BeNull();
        await strangerImports.DeleteAsync(import.Id, token);
        (await strangerImports.GetAccountImportsAsync(account.Id, token)).Should().BeEmpty();

        (await RecordsAsync(account.Id, token)).Should().HaveCount(4);

        await ownerServices.GetRequiredService<StatementImportService>().DeleteAsync(import.Id, token);

        (await RecordsAsync(account.Id, token)).Should().BeEmpty();
    }

    private static byte[] Lloyds(string[] rows) => Encoding.UTF8.GetBytes(string.Join('\n', rows.Prepend(LloydsHeadings)));

    // A pool of the signed-in user's with one account in it, or a second account in the pool the user has.
    private static async Task<Account> NewAccountAsync(ServiceProvider services, string currency = "GBP", decimal balance = 0m, DateOnly? balanceDate = null, string? numberEnd = null, CancellationToken token = default)
    {
        var poolService = services.GetRequiredService<PoolService>();
        var pool = (await poolService.GetPoolsAsync(token)).FirstOrDefault() ?? await poolService.CreateAsync("Home", "GBP", token);
        var input = new AccountInput { Name = $"Account {numberEnd}", Currency = currency, NumberEnd = numberEnd, Balance = balance, BalanceDate = balanceDate ?? _yearEnd };

        return (await services.GetRequiredService<BankAccountService>().CreateAsync(pool.Id, input, token))!;
    }

    // The account's records in the order they were stored.
    private async Task<List<Record>> RecordsAsync(int accountId, CancellationToken token)
    {
        await using var context = database.CreateContext();

        return await context.Records.AsNoTracking().Where(record => record.AccountId == accountId).OrderBy(record => record.Id).ToListAsync(token);
    }
}