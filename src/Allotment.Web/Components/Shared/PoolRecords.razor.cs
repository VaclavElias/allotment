namespace Allotment.Web.Components.Shared;

/// <summary>
/// The accounts at a bank of a pool, the records of one month or those that are not explained yet, and the
/// rules that explain a record by its words, on the pool's page. It changes them through
/// <see cref="BankAccountService"/>, <see cref="RecordService"/> and <see cref="RecordRuleService"/> and loads
/// them again whenever <see cref="ChangeNotifier"/> says a record changed, or the plan or a plot, since a
/// record names the line it pays and the plots it is given to.
/// </summary>
public partial class PoolRecords(BankAccountService accountService, RecordService recordService, RecordRuleService ruleService, ChangeNotifier changes, TimeProvider timeProvider) : CancellableComponent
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

    // The records of every month that are not explained yet, in the place of one month's.
    private bool _showsUnexplained;
    private int _unexplained;
    private List<RecordOffer> _offers = [];
    private bool _isShowingOffers;
    private List<RecordRule>? _rules;
    private int? _deletingRuleId;

    // The records that are ticked, by their ids, and those the dialog is explaining.
    private readonly HashSet<int> _chosen = [];
    private IReadOnlyList<Record>? _explaining;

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

    private string Summary => _showsUnexplained ? UnexplainedSummary : MonthSummary;

    // What came in and what went out in the month shown, for each currency the pool's accounts keep. A
    // transfer between the user's own accounts is neither, and is counted apart.
    private string MonthSummary
    {
        get
        {
            var records = _records ?? [];
            var transfers = records.Count(record => record.Explanation == RecordExplanation.Transfer);

            var sums = records
                .Where(record => record.Explanation != RecordExplanation.Transfer)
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
                })
                .ToList();

            var moved = transfers == 0 ? null : $"{Plural.Of(transfers, "transfer is", "transfers are")} not counted";

            return string.Join("; ", moved is null ? sums : [.. sums, moved]) + ".";
        }
    }

    private string UnexplainedSummary => _unexplained > (_records?.Count ?? 0)
        ? $"{Sentence(Plural.Of(_unexplained, "record is", "records are"))} not explained yet: the newest {_records?.Count} are shown, and the rest follow as these are explained."
        : $"{Sentence(Plural.Of(_unexplained, "record is", "records are"))} not explained yet.";

    private string OffersText => $"{Sentence(Plural.Of(_offers.Count, "record looks", "records look"))} like the payment of a planned line.";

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

    // A count in words starts a sentence here: "One record", not "one record".
    private static string Sentence(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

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
        _unexplained = await recordService.GetUnexplainedCountAsync(Pool.Id, DisposalToken);
        _offers = Pool.CanEdit ? await recordService.GetLineOffersAsync(Pool.Id, DisposalToken) : [];
        _rules = await ruleService.GetPoolRulesAsync(Pool.Id, DisposalToken);

        await LoadRecordsAsync();
    }

    // The records shown, and of the ticks those whose records are still among them.
    private async Task LoadRecordsAsync()
    {
        _records = _showsUnexplained
            ? await recordService.GetPoolUnexplainedAsync(Pool.Id, DisposalToken)
            : await recordService.GetPoolRecordsAsync(Pool.Id, _month, DisposalToken);

        _chosen.IntersectWith(_records.Select(record => record.Id));
    }

    private Task StepAsync(int months) => ShowAsync(_month.AddMonths(months));

    private async Task ShowAsync(Month month)
    {
        _month = month;
        _showsUnexplained = false;
        _deletingRecordId = null;

        await LoadRecordsAsync();
    }

    private async Task ShowUnexplainedAsync(bool showsUnexplained)
    {
        if (_showsUnexplained == showsUnexplained) return;

        _showsUnexplained = showsUnexplained;
        _deletingRecordId = null;

        await LoadRecordsAsync();
    }

    // What was read is shown: the month of the statement's last row.
    private Task ShowImportedAsync(StatementImport import) => import.LastDate is { } lastDate ? ShowAsync(Month.Of(lastDate)) : Task.CompletedTask;

    private void Choose(int recordId)
    {
        if (!_chosen.Remove(recordId))
        {
            _chosen.Add(recordId);
        }
    }

    private void ChooseAll() => _chosen.UnionWith((_records ?? []).Select(record => record.Id));

    private void ExplainChosen()
    {
        var chosen = (_records ?? []).Where(record => _chosen.Contains(record.Id)).ToList();

        if (chosen.Count == 0) return;

        _explaining = chosen;
    }

    // The dialog is gone, and with it the ticks: what they were for is done or was given up.
    private void StopExplaining()
    {
        _explaining = null;
        _chosen.Clear();
    }

    private async Task DeleteRuleAsync(int ruleId)
    {
        await ruleService.DeleteAsync(ruleId, DisposalToken);
        _deletingRuleId = null;
    }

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

    // An account, a record or a rule changed, or a planned line or a plot that a record names: the event comes
    // from that code, so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        if (change is not (DataChange.Records or DataChange.Plan or DataChange.Plots)) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }
}