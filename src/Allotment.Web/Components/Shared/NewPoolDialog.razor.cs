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
    private bool _isAdding;

    [Parameter]
    public EventCallback OnClosed { get; set; }

    // A second pool is most likely in the currency of the last one the user made.
    protected override async Task OnInitializedAsync()
    {
        var pools = await poolService.GetPoolsAsync(DisposalToken);

        if (pools.LastOrDefault(pool => pool.Role == PoolRole.Owner) is { } last)
        {
            _currency = last.Currency;
        }
    }

    // A second Enter while the first is being stored adds nothing.
    private async Task AddAsync()
    {
        if (_isAdding || string.IsNullOrWhiteSpace(_name)) return;

        _isAdding = true;

        var pool = await poolService.CreateAsync(_name, _currency, DisposalToken);
        await CloseAsync();

        navigation.NavigateTo($"pools/{pool.Id}");
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}