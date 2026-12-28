namespace Allotment.Web.Components.Shared;

/// <summary>
/// The accounts at a bank of a pool, on the pool's Records tab, which loads them and hands them over, since
/// the records under them need them too. It changes them through <see cref="BankAccountService"/>, and the
/// tab hears of a change from <see cref="ChangeNotifier"/>.
/// </summary>
public partial class PoolBankAccounts(BankAccountService accountService) : CancellableComponent
{
    private bool _isAdding;
    private BankAccountSummary? _editing;
    private int? _deletingId;
    private BankAccountSummary? _readingInto;

    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// The pool's accounts, or null while they are loaded.
    /// </summary>
    [Parameter]
    public IReadOnlyList<BankAccountSummary>? BankAccounts { get; set; }

    /// <summary>
    /// Asks for the records of one account, which an account's menu offers.
    /// </summary>
    [Parameter]
    public EventCallback<BankAccountSummary> OnShowRecords { get; set; }

    /// <summary>
    /// Says that a statement was read into an account, with the day of its last row.
    /// </summary>
    [Parameter]
    public EventCallback<DateOnly> OnImported { get; set; }

    /// <summary>
    /// Says that an account was changed by someone else while its dialog was open, or was gone already when
    /// it was to be deleted, so the accounts are loaded again.
    /// </summary>
    [Parameter]
    public EventCallback OnChangedMeanwhile { get; set; }

    private static string AccountNote(BankAccountSummary account)
    {
        var records = account.LastDate is { } lastDate
            ? $"{Plural.Of(account.Records, "record", "records")}, the last on {ScheduleText.Date(lastDate)}"
            : "No records yet";

        return account.NumberEnd is { } numberEnd ? $"Ends in {numberEnd} · {records}" : records;
    }

    // A change the user made takes no token: it is stored whatever page is shown by then. An account that was
    // gone already, by a change this window did not hear of, brings no notice: whoever read the accounts is asked.
    private async Task DeleteAsync(int accountId)
    {
        var result = await accountService.DeleteAsync(accountId);
        _deletingId = null;

        if (ChangeText.IsBehind(result))
        {
            await OnChangedMeanwhile.InvokeAsync();
        }
    }
}