namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that creates a pool, from whatever page is shown, and opens the new pool's page. Whoever shows it
/// takes it away when <see cref="OnClosed"/> is raised.
/// </summary>
public partial class NewPoolDialog(PoolService poolService, NavigationManager navigation) : CancellableComponent
{
    private ModalDialog? _dialog;
    private string _name = "";
    private string _currency = Currencies.Euro;
    private string? _error;
    private bool _isAdding;

    [Parameter]
    public EventCallback OnClosed { get; set; }

    // A second pool is most likely in the currency of the last one the user made.
    protected override async Task OnInitializedAsync()
    {
        var pools = await poolService.GetPoolsAsync(DisposalToken);

        if (pools.LastOrDefault(pool => pool.IsOwner) is { } last)
        {
            _currency = last.Currency;
        }
    }

    // A second Enter while the first is being stored adds nothing.
    private async Task AddAsync()
    {
        if (_isAdding || string.IsNullOrWhiteSpace(_name)) return;

        _isAdding = true;

        // A change the user made takes no token: the pool is stored whatever page is shown by then.
        var result = await poolService.CreateAsync(_name, _currency);

        _error = ChangeText.Of(result);

        // What was refused is said, and the dialog stays with what was typed.
        if (_error is not null)
        {
            _isAdding = false;
            return;
        }

        await CloseAsync();

        // A read-only user made no pool, and a shell that is gone by now opens no page.
        if (result.MadeId is { } poolId && !DisposalToken.IsCancellationRequested) navigation.NavigateTo($"pools/{poolId}");
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}