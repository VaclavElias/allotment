namespace Allotment.Web.Components.Shared;

/// <summary>
/// The records listed on the pool's Records tab, which loads them and hands them over with the view they
/// are asked for. It keeps what spans rows, the ticks and the question before a delete, and changes the
/// records through <see cref="RecordService"/>: the tab hears of a change from <see cref="ChangeNotifier"/>
/// and hands over the list read anew. It stays on the page while the list is empty, so a dialog that is open
/// stays open when the last record leaves the list.
/// </summary>
public partial class RecordList(RecordService recordService) : CancellableComponent
{
    // The records that are ticked, by their ids, those the dialog is explaining, whether they are the ticked
    // ones, and whether a note is asked for the ticked ones.
    private readonly HashSet<int> _chosen = [];
    private IReadOnlyList<RecordSummary>? _recordsToExplain;
    private bool _explainsChosen;
    private bool _isNoting;

    // What a change of the list said that the user must hear, as a note being left on records that are gone.
    private string? _said;

    private RecordSummary? _editing;
    private int? _deletingId;

    // The list and the view that were handed over last, so that what follows a new one is done once.
    private IReadOnlyList<RecordSummary>? _seenRecords;
    private RecordListView? _seenView;

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// The records listed, the newest first.
    /// </summary>
    [Parameter, EditorRequired]
    public required IReadOnlyList<RecordSummary> Records { get; set; }

    /// <summary>
    /// The pool's accounts, which a record's dialog offers: a row names its account where there are several.
    /// </summary>
    [Parameter, EditorRequired]
    public required IReadOnlyList<BankAccountSummary> BankAccounts { get; set; }

    /// <summary>
    /// What the list was asked for.
    /// </summary>
    [Parameter, EditorRequired]
    public required RecordListView View { get; set; }

    /// <summary>
    /// The line above the rows, which says what the list holds (<see cref="RecordListText.Summary"/>).
    /// </summary>
    [Parameter, EditorRequired]
    public required string Summary { get; set; }

    /// <summary>
    /// What stands in the place of the rows where there are none (<see cref="RecordListText.Nothing"/>).
    /// </summary>
    [Parameter, EditorRequired]
    public required string NothingText { get; set; }

    /// <summary>
    /// Asks for a planned line made of a record, which a row's menu offers.
    /// </summary>
    [Parameter]
    public EventCallback<RecordSummary> OnPlan { get; set; }

    /// <summary>
    /// Says that a record was changed by someone else while its dialog was open, or was gone already when it
    /// was to be deleted, so the list is loaded again.
    /// </summary>
    [Parameter]
    public EventCallback OnChangedMeanwhile { get; set; }

    protected override void OnParametersSet()
    {
        // Of the ticks those stay whose records are still listed.
        if (!ReferenceEquals(Records, _seenRecords))
        {
            _seenRecords = Records;
            _chosen.IntersectWith(Records.Select(record => record.Id));
        }

        // The question before a delete goes when the list is asked for another way, and so does what was
        // said of the list before.
        if (View != _seenView)
        {
            _seenView = View;
            _deletingId = null;
            SetNote(_isNoting, null);
        }
    }

    private void Choose(int recordId)
    {
        if (!_chosen.Remove(recordId))
        {
            _chosen.Add(recordId);
        }
    }

    // The tick above the rows: every record listed, or none of them when all are ticked already.
    private void ToggleAll()
    {
        if (_chosen.Count == Records.Count)
        {
            _chosen.Clear();
        }
        else
        {
            _chosen.UnionWith(Records.Select(record => record.Id));
        }
    }

    // The ticks are given up: the box for their note goes with them, and what was said of them.
    private void ClearChosen()
    {
        _chosen.Clear();
        SetNote(false, null);
    }

    private void ExplainChosen()
    {
        var chosen = Records.Where(record => _chosen.Contains(record.Id)).ToList();

        if (chosen.Count == 0) return;

        _recordsToExplain = chosen;
        _explainsChosen = true;
    }

    // One record, from its own row: the ticks are for something else, and stay.
    private void Explain(RecordSummary record)
    {
        _recordsToExplain = new[] { record };
        _explainsChosen = false;
    }

    // Whether the box for a note of the ticked records is open, and what is said of them, are set here alone.
    private void SetNote(bool isNoting, string? said)
    {
        _isNoting = isNoting;
        _said = said;
    }

    // The ticks stay after the note, since the same records are often explained next. A change the user
    // made takes no token: it is stored whatever page is shown by then.
    private async Task NoteChosenAsync(string note)
    {
        var chosen = Records.Where(record => _chosen.Contains(record.Id)).Select(record => record.Id).ToList();
        SetNote(false, null);

        if (chosen.Count == 0) return;

        SetNote(false, ChangeText.OfRecords(await recordService.SetNotesAsync(chosen, note)));
    }

    // The dialog is gone, and with it the ticks it was opened for: what they were for is done or was given up.
    private void StopExplaining()
    {
        _recordsToExplain = null;

        if (_explainsChosen)
        {
            ClearChosen();
        }
    }

    // A record that is gone already is what was asked for, and says nothing. It brings no notice either, so
    // whoever read the records is asked to read them again.
    private async Task DeleteAsync(int recordId)
    {
        var result = await recordService.DeleteAsync(recordId);
        _deletingId = null;

        if (ChangeText.IsBehind(result))
        {
            await OnChangedMeanwhile.InvokeAsync();
        }
    }
}