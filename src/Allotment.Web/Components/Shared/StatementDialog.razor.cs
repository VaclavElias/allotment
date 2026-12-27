using Microsoft.AspNetCore.Components.Forms;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that reads a bank's statement file into an account and takes back what was read before. The file's
/// bytes are held while the dialog is open, between what is shown and what is stored, and are gone with it (D48).
/// Whoever shows it takes it away when <see cref="OnClosed"/> is raised; the change reaches the pages as
/// <see cref="DataChange.Records"/>.
/// </summary>
public partial class StatementDialog(StatementImportService importService, Today today) : CancellableComponent
{
    // How many of the new rows are shown before they are stored: the first few (D43).
    private const int RowsShown = 5;

    private ModalDialog? _dialog;
    private List<ImportStanding>? _imports;
    private byte[]? _file;
    private StatementPreview? _preview;
    private string? _error;
    private bool _isReading;
    private bool _isAdding;
    private int? _takingBackId;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    /// <summary>
    /// The account the statement is read into, as <see cref="BankAccountService"/> gave it. Whoever may
    /// change its pool is shown the dialog.
    /// </summary>
    [Parameter, EditorRequired]
    public required AccountStanding Standing { get; set; }

    /// <summary>
    /// Raised with the import when a statement's rows were added.
    /// </summary>
    [Parameter]
    public EventCallback<StatementImport> OnAdded { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private Account Account => Standing.Account;

    private string Title => $"Statements of {Account.Name}";

    private bool CanAdd => !_isAdding && _file is not null && _preview is { NewRows.Count: > 0 };

    private string AddText => _preview is { NewRows.Count: > 0 } preview ? $"Add {Plural.Of(preview.NewRows.Count, "row", "rows")}" : "Add the new rows";

    protected override async Task OnInitializedAsync() => _imports = await importService.GetAccountImportsAsync(Account.Id, DisposalToken);

    private static string FileText(StatementPreview preview) => preview is { FirstDate: { } first, LastDate: { } last }
        ? $"{preview.Reader}: {Plural.Of(preview.RowsRead, "row", "rows")}, from {ScheduleText.Date(first)} to {ScheduleText.Date(last)}."
        : $"{preview.Reader}: the file has no rows.";

    private static string NewText(StatementPreview preview)
    {
        var readBefore = preview.RowsRead - preview.NewRows.Count;

        if (preview.RowsRead == 0) return "";

        if (preview.NewRows.Count == 0) return "Nothing in it is new: every row was read before.";

        return readBefore == 0
            ? preview.RowsRead == 1 ? "It is new." : "All of them are new."
            : $"{Plural.Of(preview.NewRows.Count, "is new", "are new")}, and {Plural.Of(readBefore, "was read before", "were read before")}.";
    }

    private static string TypedText(StatementPreview preview) =>
        $"Typed by hand already: {Plural.Of(preview.Typed, "record", "records")} of the same amount within {StatementRows.DaysApart} days. Nothing is added twice: such a record takes the bank's words, and what you typed stays as its note.";

    private string HoldsText(StatementPreview preview)
    {
        var after = new Money(preview.HoldsAfter, Account.Currency);

        if (preview.SaysBalance) return $"The statement says what the account held after its last row, so the account will hold {after}.";

        return preview.HoldsAfter == preview.HoldsNow
            ? $"The account goes on holding {after}: these rows are of days that are in it already."
            : $"The account holds {new Money(preview.HoldsNow, Account.Currency)} and will hold {after} with these rows.";
    }

    // The day a statement was read on, in the app's zone: the row keeps the instant.
    private string ReadOnText(StatementImport import) => ScheduleText.Date(today.DateOf(import.ImportedAt));

    private static string DaysText(StatementImport import) => import is { FirstDate: { } first, LastDate: { } last }
        ? first == last ? ScheduleText.Date(first) : $"{ScheduleText.Date(first)} to {ScheduleText.Date(last)}"
        : "No rows";

    // The file is read into memory and looked at; nothing is stored yet.
    private async Task ReadAsync(InputFileChangeEventArgs chosen)
    {
        _file = null;
        _preview = null;
        _error = null;

        if (chosen.File.Size > StatementImportService.MaxFileBytes)
        {
            _error = $"The file is larger than {StatementImportService.MaxFileBytes / (1024 * 1024)} MB. Export a shorter time from the bank, a year at most, and read it in parts.";
            return;
        }

        _isReading = true;

        try
        {
            await using var stream = chosen.File.OpenReadStream(StatementImportService.MaxFileBytes, DisposalToken);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory, DisposalToken);

            var file = memory.ToArray();
            _preview = await importService.GetPreviewAsync(Account.Id, file, DisposalToken);

            if (_preview is null)
            {
                _error = "This account is not yours to read a statement into.";
            }
            else
            {
                _file = file;
            }
        }
        catch (StatementRefusedException exception)
        {
            _error = exception.Message;
        }
        finally
        {
            _isReading = false;
        }
    }

    // A second click while the first is being stored adds nothing.
    private async Task AddAsync()
    {
        if (!CanAdd || _file is not { } file) return;

        _isAdding = true;
        _error = null;

        try
        {
            var import = await importService.CreateAsync(Account.Id, file, DisposalToken);

            if (import is not null) await OnAdded.InvokeAsync(import);
        }
        catch (StatementRefusedException exception)
        {
            _error = exception.Message;
            _isAdding = false;
            return;
        }

        await CloseAsync();
    }

    // The rows of a file that is still chosen are new again once their import is taken back.
    private async Task TakeBackAsync(int importId)
    {
        await importService.DeleteAsync(importId, DisposalToken);

        _takingBackId = null;
        _imports = await importService.GetAccountImportsAsync(Account.Id, DisposalToken);

        if (_file is not { } file) return;

        try
        {
            _preview = await importService.GetPreviewAsync(Account.Id, file, DisposalToken);
        }
        catch (StatementRefusedException exception)
        {
            _preview = null;
            _error = exception.Message;
        }
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}