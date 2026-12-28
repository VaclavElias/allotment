using Microsoft.AspNetCore.Components.Forms;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that reads a bank's statement file into an account and takes back what was read before. The file's
/// bytes are held while the dialog is open, between what is shown and what is stored, and are gone with it (D48).
/// Storing sends what was shown: where the account is no longer as that said, nothing is stored, and the
/// dialog shows what the file would do now (D55). Whoever shows it takes it away when <see cref="OnClosed"/>
/// is raised; the change reaches the pages as <see cref="DataChange.Records"/>.
/// </summary>
public partial class StatementDialog(StatementImportService importService, Today today) : CancellableComponent
{
    // How many of the new rows are shown before they are stored: the first few (D43).
    private const int RowsShown = 5;

    private ModalDialog? _dialog;
    private List<ImportSummary>? _imports;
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
    public required BankAccountSummary BankAccount { get; set; }

    /// <summary>
    /// Raised with the day of the statement's last row when its rows were added.
    /// </summary>
    [Parameter]
    public EventCallback<DateOnly> OnAdded { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private string Title => $"Statements of {BankAccount.Name}";

    private bool CanAdd => !_isAdding && _file is not null && _preview is { NewRows.Count: > 0 };

    private string AddText => _preview is { NewRows.Count: > 0 } preview ? $"Add {Plural.Of(preview.NewRows.Count, "row", "rows")}" : "Add the new rows";

    protected override async Task OnInitializedAsync() => _imports = await importService.GetAccountImportsAsync(BankAccount.Id, DisposalToken);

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
        var after = new Money(preview.HoldsAfter, BankAccount.Currency);

        if (preview.SaysBalance) return $"The statement says what the account held after its last row, so the account will hold {after}.";

        return preview.HoldsAfter == preview.HoldsNow
            ? $"The account goes on holding {after}: these rows are of days that are in it already."
            : $"The account holds {new Money(preview.HoldsNow, BankAccount.Currency)} and will hold {after} with these rows.";
    }

    // The day a statement was read on, in the app's zone: the row keeps the instant.
    private string ReadOnText(ImportSummary import) => ScheduleText.Date(today.DateOf(import.ImportedAt));

    private static string DaysText(ImportSummary import) => import is { FirstDate: { } first, LastDate: { } last }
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
            var answer = await importService.GetPreviewAsync(BankAccount.Id, file, DisposalToken);

            _preview = answer.Preview;
            _error = ChangeText.Of(answer.Result);

            if (answer.Preview is not null)
            {
                _file = file;
            }
        }
        finally
        {
            _isReading = false;
        }
    }

    // A second click while the first is being stored adds nothing.
    private async Task AddAsync()
    {
        if (!CanAdd || _file is not { } file || _preview is not { } shown) return;

        _isAdding = true;
        _error = null;

        // A change the user made takes no token: it is stored whatever page is shown by then.
        var answer = await importService.CreateAsync(BankAccount.Id, file, shown);

        // The account is no longer as the dialog said: nothing is stored, and what the file would do now is
        // shown for the user to look at and add again.
        if (answer.Result.Outcome == ChangeOutcome.ChangedMeanwhile && answer.Preview is { } now)
        {
            _preview = now;
            _error = "The account changed meanwhile, here or in another window, and nothing was stored. This is what the file would add now.";
            _isAdding = false;
            return;
        }

        if (ChangeText.Of(answer.Result) is { } text)
        {
            _error = text;
            _isAdding = false;
            return;
        }

        if (answer.Result.IsStored && answer.Preview?.LastDate is { } lastDate)
        {
            await OnAdded.InvokeAsync(lastDate);
        }

        await CloseAsync();
    }

    // The rows of a file that is still chosen are new again once their import is taken back.
    private async Task TakeBackAsync(int importId)
    {
        await importService.DeleteAsync(importId);

        _takingBackId = null;
        _imports = await importService.GetAccountImportsAsync(BankAccount.Id, DisposalToken);

        if (_file is not { } file) return;

        var answer = await importService.GetPreviewAsync(BankAccount.Id, file, DisposalToken);

        _preview = answer.Preview;
        _error = ChangeText.Of(answer.Result);
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}