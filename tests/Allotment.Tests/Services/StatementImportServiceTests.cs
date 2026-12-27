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

        var preview = (await importService.GetPreviewAsync(account.Id, _january, token)).Preview!;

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
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Records) ? 1 : 0;

        var import = await database.MadeImportAsync(importService.ReadInAsync(account.Id, _january, token), token);

        import.Should().BeEquivalentTo(new { BankAccountId = account.Id, UserId = (int?)user.Id, Reader = "Lloyds Bank", RowsRead = 4, RowsNew = 4, FirstDate = (DateOnly?)new DateOnly(2027, 1, 12), LastDate = (DateOnly?)new DateOnly(2027, 1, 14) });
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
        await importService.ReadInAsync(account.Id, _january, token);

        var preview = (await importService.GetPreviewAsync(account.Id, _januaryAndMore, token)).Preview!;
        preview.Should().BeEquivalentTo(new { RowsRead = 6, HoldsNow = 301.59m, HoldsAfter = 2692.00m });
        preview.NewRows.Select(row => row.Description).Should().Equal("CORNER GROCER", "SALARY");

        var second = await database.MadeImportAsync(importService.ReadInAsync(account.Id, _januaryAndMore, token), token);
        second.Should().BeEquivalentTo(new { RowsRead = 6, RowsNew = 2 });
        (await RecordsAsync(account.Id, token)).Should().HaveCount(6);

        (await importService.GetPreviewAsync(account.Id, _januaryAndMore, token)).Preview!.NewRows.Should().BeEmpty();
        (await importService.ReadInAsync(account.Id, _januaryAndMore, token)).Result.Should().Be(ChangeResult.Unchanged, "nothing in the file is new");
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

        var preview = (await importService.GetPreviewAsync(account.Id, _slovak, token)).Preview!;
        preview.Should().BeEquivalentTo(new { Reader = "Slovenská sporiteľňa", RowsRead = 3, HoldsNow = 500m, HoldsAfter = 458.80m, SaysBalance = false });

        await importService.ReadInAsync(account.Id, _slovak, token);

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

        var preview = (await importService.GetPreviewAsync(card.Id, _card, token)).Preview!;
        preview.Should().BeEquivalentTo(new { Reader = "Lloyds Bank", RowsRead = 3, HoldsNow = -100m, HoldsAfter = -42.49m, SaysBalance = false });

        await importService.ReadInAsync(card.Id, _card, token);
        await importService.ReadInAsync(card.Id, _card, token);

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

        var coffee = await database.MadeRecordAsync(recordService.CreateAsync(account.Id, new RecordInput { Date = new DateOnly(2027, 1, 10), Description = "Coffee by the river", Amount = -17m, Note = "With a friend" }, token), token);
        var groceries = await database.MadeRecordAsync(recordService.CreateAsync(account.Id, new RecordInput { Date = new DateOnly(2027, 1, 13), Description = "corner grocer", Amount = -4.34m }, token), token);
        var cash = await database.MadeRecordAsync(recordService.CreateAsync(account.Id, new RecordInput { Date = new DateOnly(2027, 1, 13), Description = "Cash taken out", Amount = -99m }, token), token);

        var preview = (await importService.GetPreviewAsync(account.Id, _january, token)).Preview!;
        preview.Should().BeEquivalentTo(new { RowsRead = 4, Typed = 2, HoldsNow = 192.63m, HoldsAfter = 301.59m });
        preview.NewRows.Should().HaveCount(4);

        var import = await database.MadeImportAsync(importService.ReadInAsync(account.Id, _january, token), token);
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
        var first = await database.MadeImportAsync(importService.ReadInAsync(account.Id, _january, token), token);
        var second = await database.MadeImportAsync(importService.ReadInAsync(account.Id, _januaryAndMore, token), token);
        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Records) ? 1 : 0;

        // A record deleted on its own is no longer the import's, and its row is new again.
        var cafe = (await RecordsAsync(account.Id, token)).Single(record => record.Description == "RIVER CAFE");
        await services.GetRequiredService<RecordService>().DeleteAsync(cafe.Id, token);
        (await importService.GetAccountImportsAsync(account.Id, token)).Single(listed => listed.Id == first.Id).Records.Should().Be(3);
        (await importService.GetPreviewAsync(account.Id, _january, token)).Preview!.NewRows.Select(row => row.Description).Should().Equal("RIVER CAFE");

        await importService.DeleteAsync(first.Id, token);

        changes.Should().Be(2);
        (await RecordsAsync(account.Id, token)).Select(record => record.Description).Should().Equal("CORNER GROCER", "SALARY");
        (await importService.GetAccountImportsAsync(account.Id, token)).Should().ContainSingle().Which.Id.Should().Be(second.Id);
        (await importService.GetPreviewAsync(account.Id, _january, token)).Preview!.NewRows.Should().HaveCount(4);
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

        (int BankAccountId, byte[] File, string Reason)[] refused =
        [
            (pounds.Id, Encoding.UTF8.GetBytes("Title,Notes\nPaint,then varnish"), "*not a statement file that is read here*Lloyds Bank*"),
            (pounds.Id, Lloyds(["12/13/2027,DEB,'12-34-56,12345678,RIVER CAFE,17.00,,295.97"]), "*Row 2*"),
            (otherDigits.Id, _january, "*ends in 5678*ends in 0042*"),
            (pounds.Id, _slovak, "*in EUR*keeps GBP*"),
            (pounds.Id, new byte[StatementImportService.MaxFileBytes + 1], "*larger than 5 MB*"),
            (pounds.Id, tooManyRows, "*20,001 rows*at most 20,000*")
        ];

        var seen = (await importService.GetPreviewAsync(pounds.Id, _january, token)).Preview!;

        foreach (var (accountId, file, reason) in refused)
        {
            var shown = await importService.GetPreviewAsync(accountId, file, token);
            var stored = await importService.CreateAsync(accountId, file, seen, token);

            shown.Preview.Should().BeNull();
            shown.Result.Refusal.Should().Match(reason);
            stored.Should().Be(shown, "storing refuses what the preview refused, with the same sentence");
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

        var account = new BankAccount { Name = "Current", Currency = "GBP", StatedBalance = 100m, StatedOn = _yearEnd, CreatedAt = _now };
        var pool = new Pool { OwnerId = owner.Id, Name = "Shared", Currency = "GBP", StartsOn = _januaryMonth, CreatedAt = _now };
        pool.BankAccounts.Add(account);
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

        var import = await database.MadeImportAsync(editorImports.ReadInAsync(account.Id, _january, token), token);
        import.UserId.Should().Be(editor.Id);

        var shownToEditor = (await editorImports.GetPreviewAsync(account.Id, _januaryAndMore, token)).Preview!;
        var notTheirs = new StatementAnswer(ChangeResult.Gone);

        (await viewerImports.GetPreviewAsync(account.Id, _januaryAndMore, token)).Should().Be(notTheirs);
        (await viewerImports.CreateAsync(account.Id, _januaryAndMore, shownToEditor, token)).Should().Be(notTheirs);
        (await viewerImports.DeleteAsync(import.Id, token)).Should().Be(ChangeResult.Gone);
        (await viewerImports.GetAccountImportsAsync(account.Id, token)).Should().ContainSingle().Which.Records.Should().Be(4);

        (await strangerImports.GetPreviewAsync(account.Id, _januaryAndMore, token)).Should().Be(notTheirs);
        (await strangerImports.CreateAsync(account.Id, _januaryAndMore, shownToEditor, token)).Should().Be(notTheirs);
        (await strangerImports.DeleteAsync(import.Id, token)).Should().Be(ChangeResult.Gone);
        (await strangerImports.GetAccountImportsAsync(account.Id, token)).Should().BeEmpty();

        (await RecordsAsync(account.Id, token)).Should().HaveCount(4);

        (await ownerServices.GetRequiredService<StatementImportService>().DeleteAsync(import.Id, token)).Should().Be(ChangeResult.Stored);

        (await RecordsAsync(account.Id, token)).Should().BeEmpty();
    }

    [Fact]
    public async Task TwoReadingsOfOneFileAtOnce_LeaveItsRowsOnce_AndTwoRowsAlikeStayTwo()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var card = await NewAccountAsync(otherWindow, numberEnd: "4321", token: token);
        var otherImports = otherWindow.GetRequiredService<StatementImportService>();

        // Two coffees of one day, which the file says in two rows that are alike, and a book.
        var file = Encoding.UTF8.GetBytes("""
            "Transaction Date","Transaction Cleared Date","Transaction Type","Transaction Description","Transaction Amount"
            "13/01/2027","14/01/2027","Not Available","RIVER CAFE","3"
            "13/01/2027","14/01/2027","Not Available","RIVER CAFE","3"
            "11/01/2027","13/01/2027","Online/phone/mail order purchase","HILL BOOKSHOP","12.99"
            """);

        var shown = (await otherImports.GetPreviewAsync(card.Id, file, token)).Preview!;
        shown.NewRows.Should().HaveCount(3);

        // Both windows were shown the same and both add: the second starts while the first is storing.
        Task<StatementAnswer>? second = null;
        var meanwhile = new BeforeCommand(BeforeCommand.InsertsInto("StatementImports"), async () =>
        {
            second = otherImports.CreateAsync(card.Id, file, shown, token);
            await database.WaitUntilBlockedAsync(second, token);

            second.IsCompleted.Should().BeFalse("the second reading waits for the account's row, which the first holds");
        });
        await using var services = database.CreateServicesFor(user, meanwhile);

        var first = await services.GetRequiredService<StatementImportService>().CreateAsync(card.Id, file, shown, token);
        var late = await second!;

        first.Result.IsStored.Should().BeTrue();
        late.Result.Should().Be(ChangeResult.ChangedMeanwhile);
        late.Preview!.NewRows.Should().BeEmpty("it read the account again under the lock, and the rows were there");
        (await RecordsAsync(card.Id, token)).Select(record => record.Description).Should().Equal("HILL BOOKSHOP", "RIVER CAFE", "RIVER CAFE");
        (await otherImports.GetAccountImportsAsync(card.Id, token)).Should().ContainSingle().Which.Records.Should().Be(3);
    }

    [Fact]
    public async Task ATypedRecordChangedAfterThePreview_StoresNothing_AndTheNewPreviewComesBack()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = await database.SignInNewUserAsync(token);
        var account = await NewAccountAsync(services, balance: 312.97m, token: token);
        var recordService = services.GetRequiredService<RecordService>();
        var importService = services.GetRequiredService<StatementImportService>();
        var coffee = TestChanges.MadeIdOf(await recordService.CreateAsync(account.Id, new RecordInput { Date = new DateOnly(2027, 1, 10), Description = "Coffee by the river", Amount = -17m }, token));
        var changes = 0;

        var shown = (await importService.GetPreviewAsync(account.Id, _january, token)).Preview!;
        shown.Typed.Should().Be(1);
        shown.IsSameAs((await importService.GetPreviewAsync(account.Id, _january, token)).Preview!).Should().BeTrue("the account is as it was");

        // The coffee is given another amount before the file is added: it is no longer the bank's row.
        await recordService.UpdateAsync(coffee, new RecordInput { Date = new DateOnly(2027, 1, 10), Description = "Coffee by the river", Amount = -18m }, token);
        services.GetRequiredService<ChangeNotifier>().Changed += _ => changes++;

        var late = await importService.CreateAsync(account.Id, _january, shown, token);

        late.Result.Should().Be(ChangeResult.ChangedMeanwhile);
        late.Preview!.Typed.Should().Be(0);
        late.Preview.HoldsAfter.Should().Be(shown.HoldsAfter, "the statement says what the account holds");
        changes.Should().Be(0);
        (await importService.GetAccountImportsAsync(account.Id, token)).Should().BeEmpty();
        (await RecordsAsync(account.Id, token)).Should().ContainSingle("nothing was stored").Which.Description.Should().Be("Coffee by the river");

        // What is shown now is what is stored.
        (await importService.CreateAsync(account.Id, _january, late.Preview, token)).Result.IsStored.Should().BeTrue();
        (await RecordsAsync(account.Id, token)).Should().HaveCount(5);
        changes.Should().Be(1);
    }

    [Fact]
    public async Task AnEditAndADeletionOfTypedRecords_WaitForTheReadingThatTakesThem()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var account = await NewAccountAsync(otherWindow, balance: 312.97m, token: token);
        var otherRecords = otherWindow.GetRequiredService<RecordService>();
        var coffee = TestChanges.MadeIdOf(await otherRecords.CreateAsync(account.Id, new RecordInput { Date = new DateOnly(2027, 1, 10), Description = "Coffee by the river", Amount = -17m }, token));
        var groceries = TestChanges.MadeIdOf(await otherRecords.CreateAsync(account.Id, new RecordInput { Date = new DateOnly(2027, 1, 13), Description = "corner grocer", Amount = -4.34m }, token));

        var shown = (await otherWindow.GetRequiredService<StatementImportService>().GetPreviewAsync(account.Id, _january, token)).Preview!;
        shown.Typed.Should().Be(2);

        // While the reading stores, a second window changes one of the typed records and deletes the other.
        Task<ChangeResult>? edit = null;
        Task<ChangeResult>? deletion = null;
        var meanwhile = new BeforeCommand(BeforeCommand.InsertsInto("StatementImports"), async () =>
        {
            edit = otherRecords.UpdateAsync(coffee, new RecordInput { Date = new DateOnly(2027, 1, 10), Description = "Coffee by the river", Amount = -18m }, token);
            await database.WaitUntilBlockedAsync(edit, token);
            deletion = otherRecords.DeleteAsync(groceries, token);
            await database.WaitUntilBlockedAsync(deletion, token, waiting: 2);

            edit.IsCompleted.Should().BeFalse("the edit waits for the account's row, which the reading holds");
            deletion.IsCompleted.Should().BeFalse("and so does the deletion");
        });
        await using var services = database.CreateServicesFor(user, meanwhile);

        var read = await services.GetRequiredService<StatementImportService>().CreateAsync(account.Id, _january, shown, token);
        var edited = await edit!;
        var deleted = await deletion!;

        read.Result.IsStored.Should().BeTrue("the typed records were there for it, as the preview said");
        edited.Refusal.Should().Match("*the bank's*", "the record took the bank's row, so it is no longer changed by hand");
        deleted.Should().Be(ChangeResult.Stored, "a record of a statement is deleted like any other");

        var records = await RecordsAsync(account.Id, token);
        records.Should().HaveCount(3);
        records.Single(record => record.Id == coffee).Should().BeEquivalentTo(new { Description = "RIVER CAFE", Amount = -17m, Note = "Coffee by the river", ImportId = read.Result.MadeId });
    }

    // The rows of a statement are amounts in the account's currency, as it was when the file was shown. A
    // change of the currency waits for the reading that stores them, and is refused once they are there (D55).
    [Fact]
    public async Task AChangeOfTheAccountsCurrency_WaitsForTheReading_AndIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var account = await NewAccountAsync(otherWindow, token: token);
        var otherAccounts = otherWindow.GetRequiredService<BankAccountService>();
        var inYen = new BankAccountInput { Name = account.Name, Currency = "JPY", Balance = 0m, BalanceDate = _yearEnd };

        var shown = (await otherWindow.GetRequiredService<StatementImportService>().GetPreviewAsync(account.Id, _january, token)).Preview!;

        Task<ChangeResult>? change = null;
        var meanwhile = new BeforeCommand(BeforeCommand.InsertsInto("StatementImports"), async () =>
        {
            change = otherAccounts.UpdateAsync(account.Id, inYen, token);
            await database.WaitUntilBlockedAsync(change, token);

            change.IsCompleted.Should().BeFalse("the change waits for the account's row, which the reading holds");
        });
        await using var services = database.CreateServicesFor(user, meanwhile);

        var read = await services.GetRequiredService<StatementImportService>().CreateAsync(account.Id, _january, shown, token);
        var changed = await change!;

        read.Result.IsStored.Should().BeTrue();
        changed.Outcome.Should().Be(ChangeOutcome.Refused);
        changed.Refusal.Should().Match("*keeps its currency*GBP*");
        (await RecordsAsync(account.Id, token)).Should().HaveCount(shown.NewRows.Count);
    }

    [Fact]
    public async Task AReadingThatMeetsAnImportBeingTakenBack_WaitsForIt_AndStoresNothing()
    {
        var token = TestContext.Current.CancellationToken;
        var (otherWindow, user) = await database.CreateServicesForNewUserAsync(token);
        await using var otherDisposal = otherWindow;
        var account = await NewAccountAsync(otherWindow, token: token);
        var otherImports = otherWindow.GetRequiredService<StatementImportService>();
        var first = TestChanges.MadeIdOf((await otherImports.ReadInAsync(account.Id, _january, token)).Result);

        var shown = (await otherImports.GetPreviewAsync(account.Id, _januaryAndMore, token)).Preview!;
        shown.NewRows.Should().HaveCount(2);

        // The first import is taken back, and before its records go a second window adds the later file.
        Task<StatementAnswer>? reading = null;
        var meanwhile = new BeforeCommand(BeforeCommand.DeletesFrom("Records"), async () =>
        {
            reading = otherImports.CreateAsync(account.Id, _januaryAndMore, shown, token);
            await database.WaitUntilBlockedAsync(reading, token);

            reading.IsCompleted.Should().BeFalse("the reading waits for the account's row, which the deletion holds");
        });
        await using var services = database.CreateServicesFor(user, meanwhile);

        (await services.GetRequiredService<StatementImportService>().DeleteAsync(first, token)).Should().Be(ChangeResult.Stored);
        var late = await reading!;

        late.Result.Should().Be(ChangeResult.ChangedMeanwhile);
        late.Preview!.NewRows.Should().HaveCount(6, "every row of the file is new now");
        (await RecordsAsync(account.Id, token)).Should().BeEmpty("two rows that were shown as new are not added to an account that lost the other four");
        (await otherImports.GetAccountImportsAsync(account.Id, token)).Should().BeEmpty();
    }

    private static byte[] Lloyds(string[] rows) => Encoding.UTF8.GetBytes(string.Join('\n', rows.Prepend(LloydsHeadings)));

    // A pool of the signed-in user's with one account in it, or a second account in the pool the user has.
    private async Task<BankAccount> NewAccountAsync(ServiceProvider services, string currency = "GBP", decimal balance = 0m, DateOnly? balanceDate = null, string? numberEnd = null, CancellationToken token = default)
    {
        var poolService = services.GetRequiredService<PoolService>();
        var poolId = (await poolService.GetPoolsAsync(token)).FirstOrDefault()?.Id ?? (await poolService.CreateAsync("Home", "GBP", token)).Id;
        var input = new BankAccountInput { Name = $"Account {numberEnd}", Currency = currency, NumberEnd = numberEnd, Balance = balance, BalanceDate = balanceDate ?? _yearEnd };

        return await database.MadeAccountAsync(services.GetRequiredService<BankAccountService>().CreateAsync(poolId, input, token), token);
    }

    // The account's records in the order they were stored.
    private async Task<List<Record>> RecordsAsync(int accountId, CancellationToken token)
    {
        await using var context = database.CreateContext();

        return await context.Records.AsNoTracking().Where(record => record.BankAccountId == accountId).OrderBy(record => record.Id).ToListAsync(token);
    }
}