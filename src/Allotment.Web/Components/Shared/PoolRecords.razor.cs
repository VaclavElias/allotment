namespace Allotment.Web.Components.Shared;

/// <summary>
/// The accounts at a bank of a pool and the records of one month, on the pool's page. It changes them through
/// <see cref="BankAccountService"/> and <see cref="RecordService"/> and loads them again whenever
/// <see cref="ChangeNotifier"/> says a record changed, or the plan, since a record names the line it pays.
/// </summary>
public partial class PoolRecords(BankAccountService accountService, RecordService recordService, ChangeNotifier changes, TimeProvider timeProvider) : CancellableComponent
{
    private List<AccountStanding>? _accounts;
    private List<Record>? _records;
    private Month _month;
    private int _loadedPoolId;
    private bool _isAddingAccount;
    private AccountStanding? _editingAccount;
    private int? _deletingAccountId;
    private bool _isAddingRecord;
    private Record? _editingRecord;
    private int? _deletingRecordId;
    private AccountStanding? _readingInto;

    // The account the last record was typed into, which the next one starts in: kept while the tab is shown.
    private int? _lastAccountId;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    [Parameter, EditorRequired]
    public required Pool Pool { get; set; }

    private DateOnly Today => DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

    private Month ThisMonth => Month.Of(Today);

    private bool HasAccounts => _accounts is { Count: > 0 };

    private string NewRecordTitle => IsReadOnly ? ReadOnlyUser.CannotAdd : HasAccounts ? "New record" : "Add an account first";

    // A record typed into the month of today starts with today, and into another month with its first day.
    private DateOnly NewRecordDay => _month == ThisMonth ? Today : _month.FirstDay;

    // What came in and what went out in the month shown, for each currency the pool's accounts keep.
    private string Summary => string.Join("; ", (_records ?? [])
        .GroupBy(record => record.Account?.Currency ?? Pool.Currency)
        .OrderBy(group => group.Key, StringComparer.Ordinal)
        .Select(group =>
        {
            var cameIn = group.Where(record => record.Amount > 0).Sum(record => record.Amount);
            var wentOut = -group.Where(record => record.Amount < 0).Sum(record => record.Amount);

            return (cameIn, wentOut) switch
            {
                (> 0, > 0) => $"{new Money(cameIn, group.Key)} came in and {new Money(wentOut, group.Key)} went out",
                (> 0, _) => $"{new Money(cameIn, group.Key)} came in",
                _ => $"{new Money(wentOut, group.Key)} went out"
            };
        })) + ".";

    protected override void OnInitialized()
    {
        _month = ThisMonth;
        changes.Changed += OnChanged;
    }

    // The page hands over a pool loaded anew after every change, so the accounts and the records are loaded
    // once for each pool and after that when the notifier says so.
    protected override async Task OnParametersSetAsync()
    {
        if (_loadedPoolId == Pool.Id) return;

        _loadedPoolId = Pool.Id;
        await LoadAsync();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    private static string AccountNote(AccountStanding standing)
    {
        var records = standing.LastDate is { } lastDate
            ? $"{Plural.Of(standing.Records, "record", "records")}, the last on {ScheduleText.Date(lastDate)}"
            : "No records yet";

        return standing.Account.NumberEnd is { } numberEnd ? $"Ends in {numberEnd} · {records}" : records;
    }

    private async Task LoadAsync()
    {
        _accounts = await accountService.GetPoolAccountsAsync(Pool.Id, DisposalToken);
        _records = await recordService.GetPoolRecordsAsync(Pool.Id, _month, DisposalToken);
    }

    private Task StepAsync(int months) => ShowAsync(_month.AddMonths(months));

    private async Task ShowAsync(Month month)
    {
        _month = month;
        _deletingRecordId = null;
        _records = await recordService.GetPoolRecordsAsync(Pool.Id, _month, DisposalToken);
    }

    // What was read is shown: the month of the statement's last row.
    private Task ShowImportedAsync(StatementImport import) => import.LastDate is { } lastDate ? ShowAsync(Month.Of(lastDate)) : Task.CompletedTask;

    private async Task DeleteAccountAsync(int accountId)
    {
        await accountService.DeleteAsync(accountId, DisposalToken);
        _deletingAccountId = null;
    }

    private async Task DeleteRecordAsync(int recordId)
    {
        await recordService.DeleteAsync(recordId, DisposalToken);
        _deletingRecordId = null;
    }

    // An account or a record changed, or a planned line that a record names: the event comes from that code,
    // so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        if (change is not (DataChange.Records or DataChange.Plan)) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }
}