namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that adds an account at a bank to a pool, or changes one. Whoever shows it takes it away when
/// <see cref="OnClosed"/> is raised; the change reaches the pages as <see cref="DataChange.Records"/>.
/// </summary>
public partial class BankAccountDialog(BankAccountService accountService) : CancellableComponent
{
    private ModalDialog? _dialog;
    private string _name = "";
    private decimal? _balance;
    private string _currency = Currencies.Euro;
    private string _numberEnd = "";
    private string? _error;
    private bool _isSaving;

    /// <summary>
    /// The pool the account is of.
    /// </summary>
    [Parameter, EditorRequired]
    public required Pool Pool { get; set; }

    /// <summary>
    /// The account to change with what it holds, as <see cref="BankAccountService"/> gave it; null for a new one.
    /// </summary>
    [Parameter]
    public AccountStanding? Standing { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private string Title => Standing is null ? "New account" : "Account";

    private bool HasRecords => Standing is { Records: > 0 };

    private string BalanceNote => HasRecords
        ? "What the bank says it holds today. Its records stay as they are: what it held before the first of them is worked out again."
        : "What the bank says it holds today. An account that is owed on, as a credit card is, holds less than nothing: type a minus before it.";

    // An empty box of what it holds is nothing held.
    private bool IsComplete => !string.IsNullOrWhiteSpace(_name) && (_numberEnd.Trim().Length == 0 || IsFourDigits(_numberEnd.Trim()));

    // The values are taken once, so a parent that renders again does not undo what is being typed.
    protected override void OnInitialized()
    {
        _currency = Pool.Currency;

        if (Standing is not { } standing) return;

        _name = standing.Account.Name;
        _currency = standing.Account.Currency;
        _balance = Currencies.Round(standing.Balance, _currency);
        _numberEnd = standing.Account.NumberEnd ?? "";
    }

    private static bool IsFourDigits(string text) => text.Length == Account.NumberEndLength && text.All(char.IsAsciiDigit);

    // A second Enter while the first is being stored adds nothing.
    private async Task SaveAsync()
    {
        if (_isSaving || !IsComplete) return;

        _isSaving = true;
        _error = null;

        var input = new AccountInput { Name = _name, Currency = _currency, NumberEnd = _numberEnd, Balance = _balance ?? 0m };

        try
        {
            if (Standing is { } standing)
            {
                await accountService.UpdateAsync(standing.Account.Id, input, DisposalToken);
            }
            else
            {
                await accountService.CreateAsync(Pool.Id, input, DisposalToken);
            }
        }
        catch (ArgumentException exception)
        {
            // What the service refuses says what is wrong, such as a currency changed under records.
            _error = RefusalText.Of(exception);
            _isSaving = false;
            return;
        }

        await CloseAsync();
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}