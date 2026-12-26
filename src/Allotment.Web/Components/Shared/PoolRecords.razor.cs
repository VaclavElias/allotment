using Allotment.Domain.Records;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// The accounts at a bank of a pool and the records of one month, of every month or those that are not
/// explained yet, money in, money out or both, with a search among them, on the pool's page. It changes them through
/// <see cref="BankAccountService"/> and <see cref="RecordService"/> and loads them again whenever
/// <see cref="ChangeNotifier"/> says a record changed, or the plan or a plot, since a record names the line it
/// pays and the plots it is given to.
/// </summary>
public partial class PoolRecords(BankAccountService accountService, RecordService recordService, ChangeNotifier changes, TimeProvider timeProvider) : CancellableComponent
{
    // How long the typing of a search must have stopped before the list follows it.
    private static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(300);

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

    // Which records are listed, which way their money went, and what was typed to search among them. Each key
    // typed counts one up, so a search waits until the typing stops.
    private RecordsShown _shown;
    private RecordDirection _direction;
    private string _search = "";
    private int _typed;

    // The search the address asked for that was taken last, so that it is taken once.
    private string? _found;

    // The examples of searches under the box, while they are shown. They are made when they are asked for and
    // stay as they are, so the list they are tried on does not change them.
    private List<SearchExample>? _examples;
    private int _unexplained;
    private List<RecordOffer> _offers = [];
    private bool _isShowingOffers;

    // What repeats with no planned line, whether its list is shown, the one a planned line is being made
    // of, and whether that one was picked in the list, which is then shown again.
    private List<Repeat> _repeats = [];
    private bool _isShowingRepeats;
    private Repeat? _planning;
    private bool _plansFromList;

    // The records that are ticked, by their ids, those the dialog is explaining, and whether a note is asked
    // for the ticked ones.
    private readonly HashSet<int> _chosen = [];
    private IReadOnlyList<Record>? _explaining;
    private bool _isNoting;

    // The account the last record was typed into, which the next one starts in: kept while the tab is shown.
    private int? _lastAccountId;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    [Parameter, EditorRequired]
    public required Pool Pool { get; set; }

    /// <summary>
    /// A search to start with, which a link brought, as a total's does: it stands in the box as if it were
    /// typed, among the records of every month, and can be typed on.
    /// </summary>
    [Parameter]
    public string? Find { get; set; }

    private DateOnly Today => DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

    private Month ThisMonth => Month.Of(Today);

    private bool HasAccounts => _accounts is { Count: > 0 };

    private string NewRecordTitle => IsReadOnly ? ReadOnlyUser.CannotAdd : HasAccounts ? "New record" : "Add an account first";

    // A record typed into the month of today starts with today, and into another month with its first day.
    private DateOnly NewRecordDay => _month == ThisMonth ? Today : _month.FirstDay;

    private bool IsSearching => RecordSearch.IsAny(_search);

    // The list holds a part of what the switch asks for: what a search found, or one way of the money alone.
    private bool IsNarrowed => IsSearching || _direction != RecordDirection.Any;

    // A list of more than one month shows each day with its year.
    private bool ShowsYears => _shown != RecordsShown.Month;

    // What the list is asked for: the same filter again says the list on the page is still the one wanted.
    private RecordFilter Filter => new()
    {
        Month = _shown == RecordsShown.Month ? _month : null,
        IsUnexplained = _shown == RecordsShown.Unexplained,
        Direction = _direction,
        Search = IsSearching ? _search.Trim() : null
    };

    // Of every month only the newest are listed: true where the list is as long as it can be.
    private bool IsCutShort => _shown != RecordsShown.Month && _records?.Count == RecordService.MostShown;

    private string Summary
    {
        get
        {
            var count = _records?.Count ?? 0;

            if (IsNarrowed)
            {
                return IsCutShort
                    ? $"The newest {count} found are shown: {Sums}."
                    : $"{Sentence(Plural.Of(count, "record", "records"))} found: {Sums}.";
            }

            return _shown switch
            {
                RecordsShown.Unexplained => UnexplainedSummary,
                RecordsShown.All when IsCutShort => $"The newest {count} records are shown: search to find an older one.",
                RecordsShown.All => $"{Sentence(Plural.Of(count, "record", "records"))}, of every month.",
                _ => $"{Sums}."
            };
        }
    }

    private string NothingText
    {
        get
        {
            if (!HasAccounts) return "A record is in an account: add an account first.";

            var where = _shown switch
            {
                RecordsShown.Unexplained => "that is not explained yet",
                RecordsShown.All => null,
                _ => $"in {_month.Name}"
            };

            var way = _direction switch
            {
                RecordDirection.In => "in",
                RecordDirection.Out => "out",
                _ => null
            };

            if (IsSearching) return $"No record{(where is null ? null : $" {where}")} has \"{_search.Trim()}\"{(way is null ? null : $" among the money {way}")}.";

            var moved = _direction == RecordDirection.In ? "came in" : "went out";

            return (_shown, way) switch
            {
                (RecordsShown.Unexplained, null) => "Every record is explained.",
                (RecordsShown.Unexplained, _) => $"No money {way} waits to be explained.",
                (RecordsShown.All, null) => "No records yet.",
                (RecordsShown.All, _) => $"No money {moved} yet.",
                (_, null) => $"No records in {_month.Name}.",
                _ => $"No money {moved} in {_month.Name}."
            };
        }
    }

    // What came in and what went out among the records listed, for each currency the pool's accounts keep. A
    // transfer between the user's own accounts is neither, and is counted apart.
    private string Sums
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

            return string.Join("; ", moved is null ? sums : [.. sums, moved]);
        }
    }

    private string UnexplainedSummary => _unexplained > (_records?.Count ?? 0)
        ? $"{Sentence(Plural.Of(_unexplained, "record is", "records are"))} not explained yet: the newest {_records?.Count} are shown, and the rest follow as these are explained."
        : $"{Sentence(Plural.Of(_unexplained, "record is", "records are"))} not explained yet.";

    private string RepeatsText => $"{Sentence(Plural.Of(_repeats.Count, "payment repeats", "payments repeat"))} with no planned line.";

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
        var isAsked = Find != _found && RecordSearch.IsAny(Find);
        _found = Find;

        if (isAsked)
        {
            _shown = RecordsShown.All;
            _search = Find?.Trim() ?? "";
            _typed++;
            _deletingRecordId = null;
        }

        if (_loadedPoolId != Pool.Id)
        {
            _loadedPoolId = Pool.Id;
            await LoadAsync();
        }
        else if (isAsked)
        {
            await LoadRecordsAsync();
        }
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
        _repeats = Pool.CanEdit ? await recordService.GetRepeatsAsync(Pool.Id, DisposalToken) : [];

        await LoadRecordsAsync();
    }

    // The records shown, and of the ticks those whose records are still among them. A list that comes back
    // after something else was asked for is not the one wanted any more, and is dropped.
    private async Task LoadRecordsAsync()
    {
        var asked = Filter;
        var records = await recordService.GetPoolRecordsAsync(Pool.Id, asked, DisposalToken);

        if (asked != Filter) return;

        _records = records;
        _chosen.IntersectWith(records.Select(record => record.Id));
    }

    private Task StepAsync(int months) => ShowAsync(_month.AddMonths(months));

    private async Task ShowAsync(Month month)
    {
        _month = month;
        _shown = RecordsShown.Month;
        _deletingRecordId = null;

        await LoadRecordsAsync();
    }

    private async Task ShowAsync(RecordsShown shown)
    {
        if (_shown == shown) return;

        _shown = shown;
        _deletingRecordId = null;

        await LoadRecordsAsync();
    }

    private async Task ShowAsync(RecordDirection direction)
    {
        if (_direction == direction) return;

        _direction = direction;
        _deletingRecordId = null;

        await LoadRecordsAsync();
    }

    // The list follows what is typed once the typing has stopped for a moment, so a word is not asked for
    // letter by letter.
    private async Task SearchAsync()
    {
        var typed = ++_typed;

        try
        {
            await Task.Delay(_searchDelay, DisposalToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (typed != _typed) return;

        _deletingRecordId = null;

        await LoadRecordsAsync();
    }

    // What was read is shown: the month of the statement's last row, with no search that could hide it.
    private async Task ShowImportedAsync(StatementImport import)
    {
        if (import.LastDate is not { } lastDate) return;

        _search = "";
        _typed++;

        await ShowAsync(Month.Of(lastDate));
    }

    // The records of one account, of every month: the search says which, so it can be typed on, or emptied.
    private Task ShowAccountAsync(Account account)
    {
        _shown = RecordsShown.All;

        return SearchForAsync(RecordSearch.AccountTerm(account.Name));
    }

    // A search that is not typed, an example's or an account's: it stands in the box as if it were.
    private async Task SearchForAsync(string text)
    {
        _search = text;
        _typed++;
        _deletingRecordId = null;

        await LoadRecordsAsync();
    }

    private void ToggleExamples() => _examples = _examples is null
        ? RecordSearchExamples.For(Pool, [.. (_accounts ?? []).Select(standing => standing.Account)], _records?.FirstOrDefault())
        : null;

    private void Choose(int recordId)
    {
        if (!_chosen.Remove(recordId))
        {
            _chosen.Add(recordId);
        }
    }

    private void ChooseAll() => _chosen.UnionWith((_records ?? []).Select(record => record.Id));

    // The tick above the rows: every record listed, or none of them when all are ticked already.
    private void ToggleAll()
    {
        if (_chosen.Count == (_records?.Count ?? 0))
        {
            _chosen.Clear();
        }
        else
        {
            ChooseAll();
        }
    }

    private void ExplainChosen()
    {
        var chosen = (_records ?? []).Where(record => _chosen.Contains(record.Id)).ToList();

        if (chosen.Count == 0) return;

        _explaining = chosen;
    }

    // The ticks stay after the note, since the same records are often explained next.
    private async Task NoteChosenAsync(string note)
    {
        var chosen = (_records ?? []).Where(record => _chosen.Contains(record.Id)).Select(record => record.Id).ToList();
        _isNoting = false;

        if (chosen.Count == 0) return;

        await recordService.SetNotesAsync(chosen, note, DisposalToken);
    }

    // A planned line for one record: where the record is one of several that repeat, the line is made of
    // them all, and else of the record alone.
    private void Plan(Record record)
    {
        _planning = _repeats.FirstOrDefault(repeat => repeat.Records.Any(seen => seen.Id == record.Id)) ?? Repeats.Of(record);
        _plansFromList = false;
    }

    private void PlanFromList(Repeat repeat)
    {
        _planning = repeat;
        _plansFromList = true;
    }

    // The list of what repeats comes back after one of it was planned or given up, while it has any left.
    private void StopPlanning()
    {
        _planning = null;
        _isShowingRepeats = _plansFromList && _repeats.Count > 0;
        _plansFromList = false;
    }

    // The dialog is gone, and with it the ticks: what they were for is done or was given up.
    private void StopExplaining()
    {
        _explaining = null;
        _chosen.Clear();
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

    // An account or a record changed, or a planned line or a plot that a record names: the event comes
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