namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that types a record into an account, or changes one. Whoever shows it takes it away when
/// <see cref="OnClosed"/> is raised; the change reaches the pages as <see cref="DataChange.Records"/>.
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
    public required IReadOnlyList<AccountStanding> Accounts { get; set; }

    /// <summary>
    /// The record to change, as <see cref="RecordService"/> gave it, with its account; null for a new one.
    /// </summary>
    [Parameter]
    public Record? Record { get; set; }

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
    public int? AccountId { get; set; }

    /// <summary>
    /// Raised with the account's id when a record was added to it, so the next one starts there.
    /// </summary>
    [Parameter]
    public EventCallback<int> OnAdded { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private string Title => Record is null ? "New record" : "Record";

    // What a statement said is the bank's: such a record takes only a note.
    private bool IsFromStatement => Record is { RowKey: not null };

    private Account? ChosenAccount => Record?.Account ?? Accounts.FirstOrDefault(standing => standing.Account.Id == _accountId)?.Account;

    private string Currency => ChosenAccount?.Currency ?? Currencies.Euro;

    private bool IsComplete => IsFromStatement || (!string.IsNullOrWhiteSpace(_description) && _amount > 0 && ChosenAccount is not null);

    // The values are taken once, so a parent that renders again does not undo what is being typed.
    protected override void OnInitialized()
    {
        _date = Day;
        _accountId = Accounts.FirstOrDefault(standing => standing.Account.Id == AccountId)?.Account.Id ?? (Accounts.Count > 0 ? Accounts[0].Account.Id : 0);

        if (Record is not { } record) return;

        _description = record.Description;
        _isIn = record.Amount > 0;
        _amount = Currencies.Round(Math.Abs(record.Amount), record.Account?.Currency ?? Currencies.Euro);
        _date = record.Date;
        _accountId = record.AccountId;
        _note = record.Note ?? "";
    }

    // A second Enter while the first is being stored adds nothing.
    private async Task SaveAsync()
    {
        if (_isSaving || !IsComplete) return;

        _isSaving = true;
        _error = null;

        try
        {
            if (IsFromStatement && Record is { } read)
            {
                await recordService.SetNoteAsync(read.Id, _note, DisposalToken);
            }
            else if (_amount is { } amount)
            {
                var input = new RecordInput { Date = _date, Description = _description, Amount = _isIn ? amount : -amount, Note = _note };

                if (Record is { } record)
                {
                    await recordService.UpdateAsync(record.Id, input, DisposalToken);
                }
                else
                {
                    await recordService.CreateAsync(_accountId, input, DisposalToken);
                    await OnAdded.InvokeAsync(_accountId);
                }
            }
        }
        catch (ArgumentException exception)
        {
            // What the service refuses says what is wrong, such as an amount that rounds to nothing.
            _error = RefusalText.Of(exception);
            _isSaving = false;
            return;
        }

        await CloseAsync();
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}