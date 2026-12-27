namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that types a record into an account, or changes one. Where the change was refused, the dialog
/// stays open with what was typed and says why. Whoever shows it takes it away when <see cref="OnClosed"/>
/// is raised; the change reaches the pages as <see cref="DataChange.Records"/>.
/// </summary>
public partial class RecordDialog(RecordService recordService) : CancellableComponent
{
    private ModalDialog? _dialog;
    private string _description = "";
    private bool _isIn;
    private decimal? _amount;
    private DateOnly _date;
    private int _accountId;
    private string _note = "";
    private string? _error;
    private bool _isSaving;

    /// <summary>
    /// The pool's accounts, of which a new record goes into one.
    /// </summary>
    [Parameter, EditorRequired]
    public required IReadOnlyList<BankAccountSummary> BankAccounts { get; set; }

    /// <summary>
    /// The record to change, as <see cref="RecordQueries"/> gave it; null for a new one.
    /// </summary>
    [Parameter]
    public RecordSummary? Record { get; set; }

    /// <summary>
    /// The day a new record starts with: today, or a day of the month the list shows.
    /// </summary>
    [Parameter]
    public DateOnly Day { get; set; }

    /// <summary>
    /// The account a new record starts in, the one the last record went into; the first of the accounts
    /// where it is null or gone.
    /// </summary>
    [Parameter]
    public int? BankAccountId { get; set; }

    /// <summary>
    /// Raised with the account's id when a record was added to it, so the next one starts there.
    /// </summary>
    [Parameter]
    public EventCallback<int> OnAdded { get; set; }

    /// <summary>
    /// Raised where the save found that what the page shows is no longer so, changed meanwhile or gone:
    /// whoever shows the list reads it again behind the dialog.
    /// </summary>
    [Parameter]
    public EventCallback OnChangedMeanwhile { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private string Title => Record is null ? "New record" : "Record";

    // What a statement said is the bank's: such a record takes only a note.
    private bool IsFromStatement => Record is { IsFromStatement: true };

    private BankAccountSummary? ChosenAccount => BankAccounts.FirstOrDefault(account => account.Id == _accountId);

    // A record says its own account's currency and name, so both are there whatever the accounts listed are.
    private string Currency => Record?.Currency ?? ChosenAccount?.Currency ?? Currencies.Euro;

    private string? AccountName => Record?.BankAccountName ?? ChosenAccount?.Name;

    private bool IsComplete => IsFromStatement || (!string.IsNullOrWhiteSpace(_description) && _amount > 0 && AccountName is not null);

    // The values are taken once, so a parent that renders again does not undo what is being typed.
    protected override void OnInitialized()
    {
        _date = Day;
        _accountId = BankAccounts.FirstOrDefault(account => account.Id == BankAccountId)?.Id ?? (BankAccounts.Count > 0 ? BankAccounts[0].Id : 0);

        if (Record is not { } record) return;

        _description = record.Description;
        _isIn = record.Amount > 0;
        _amount = Currencies.Round(Math.Abs(record.Amount), record.Currency);
        _date = record.Date;
        _accountId = record.BankAccountId;
        _note = record.Note ?? "";
    }

    // A second Enter while the first is being stored adds nothing.
    private async Task SaveAsync()
    {
        if (_isSaving || !IsComplete) return;

        _isSaving = true;
        _error = null;

        var result = await StoreAsync();

        // What was changed by somebody this page did not hear of is read again behind the dialog.
        if (ChangeText.IsBehind(result)) await OnChangedMeanwhile.InvokeAsync();

        // What the service refuses says what is wrong, such as an amount that rounds to nothing, and the
        // dialog stays with what was typed.
        if (ChangeText.Of(result) is { } text)
        {
            _error = text;
            _isSaving = false;
            return;
        }

        await CloseAsync();
    }

    // A change the user made takes no token: it is stored whatever page is shown by then.
    private async Task<ChangeResult> StoreAsync()
    {
        if (IsFromStatement && Record is { } read) return await recordService.SetNoteAsync(read.Id, _note);

        if (_amount is not { } amount) return ChangeResult.Unchanged;

        var input = new RecordInput { Date = _date, Description = _description, Amount = _isIn ? amount : -amount, Note = _note };

        if (Record is { } record) return await recordService.UpdateAsync(record.Id, input);

        var result = await recordService.CreateAsync(_accountId, input);

        if (result.IsStored) await OnAdded.InvokeAsync(_accountId);

        return result;
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}