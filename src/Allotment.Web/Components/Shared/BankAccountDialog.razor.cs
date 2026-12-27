namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that adds an account at a bank to a pool, or changes one. Whoever shows it takes it away when
/// <see cref="OnClosed"/> is raised; the change reaches the pages as <see cref="DataChange.Records"/>.
/// </summary>
public partial class BankAccountDialog(BankAccountService accountService, Today today) : CancellableComponent
{
    private ModalDialog? _dialog;
    private string _name = "";
    private decimal? _balance;
    private DateOnly _balanceDate;
    private string _currency = Currencies.Euro;
    private string _numberEnd = "";
    private string? _error;
    private bool _isSaving;

    /// <summary>
    /// The pool the account is of.
    /// </summary>
    [Parameter, EditorRequired]
    public required PoolSummary Pool { get; set; }

    /// <summary>
    /// The account to change with what it holds, as <see cref="BankAccountService"/> gave it; null for a new one.
    /// </summary>
    [Parameter]
    public BankAccountSummary? BankAccount { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    private string Title => BankAccount is null ? "New account" : "Account";

    private bool HasRecords => BankAccount is { Records: > 0 };

    private string BalanceNote => HasRecords
        ? "What the bank says it holds, and the day it says so for. Its records stay as they are: those of later days are added to it, and those of that day and before are in it already."
        : "What the bank says it holds, and the day it says so for. A record of a later day is added to it; one of that day or before is in it already. An account that is owed on, as a credit card is, holds less than nothing: type a minus before it.";

    // An empty box of what it holds is nothing held.
    private bool IsComplete => !string.IsNullOrWhiteSpace(_name) && (_numberEnd.Trim().Length == 0 || IsFourDigits(_numberEnd.Trim()));

    // The values are taken once, so a parent that renders again does not undo what is being typed.
    protected override void OnInitialized()
    {
        _currency = Pool.Currency;
        _balanceDate = today.Date;

        if (BankAccount is not { } account) return;

        _name = account.Name;
        _currency = account.Currency;
        _balance = Currencies.Round(account.Balance, _currency);
        _numberEnd = account.NumberEnd ?? "";

        // What it holds is after every record it has, so it is said for the day of the last one where that is to come.
        if (account.LastDate > _balanceDate) _balanceDate = account.LastDate.Value;
    }

    // The length is the entity's, named with its namespace: BankAccount alone is the account this dialog changes.
    private static bool IsFourDigits(string text) => text.Length == Domain.BankAccount.NumberEndLength && text.All(char.IsAsciiDigit);

    // A second Enter while the first is being stored adds nothing.
    private async Task SaveAsync()
    {
        if (_isSaving || !IsComplete) return;

        _isSaving = true;
        _error = null;

        var input = new BankAccountInput { Name = _name, Currency = _currency, NumberEnd = _numberEnd, Balance = _balance ?? 0m, BalanceDate = _balanceDate };

        try
        {
            if (BankAccount is { } account)
            {
                await accountService.UpdateAsync(account.Id, input, DisposalToken);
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