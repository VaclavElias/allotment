using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// The overview: the pools the signed-in user sees with the current month's sums, their total in the summary
/// currency, which is picked here, and the months ahead of all of them together. A user with no pool is asked
/// for the first one. The sums are the projection service's, and are asked for again after every change.
/// </summary>
public partial class Overview(ProjectionService projectionService, UserSettingsService settingsService, ChangeNotifier changes) : CancellableComponent
{
    // The sums of a month, in the order of the tables' columns, each with the tab of a pool's page that its
    // amount comes from. Below md only those that say where the plan stands are shown, so the table has room.
    private static readonly Column[] _columns =
    [
        new("Comes in", sums => sums.Income, "lines", "its incomes, on the Lines tab"),
        new("Allotted", sums => sums.Allotted, "allotments", "its allotments", IsWide: true),
        new("Goes out", sums => sums.Spent, "lines", "its commitments, on the Lines tab", IsWide: true),
        new("Not allotted", sums => sums.Remainder, null, "its months", CanBeShort: true),
        new("In plots", sums => sums.InPlots, "plots", "its plots", CanBeShort: true)
    ];

    private OverviewProjection? _overview;
    private int _picks;
    private bool _isAddingPool;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    private Month Now => projectionService.CurrentMonth;

    private string[] PoolCurrencies => _overview is null ? [] : [.. _overview.Pools.Select(pool => pool.Pool.Currency).Distinct().Order(StringComparer.Ordinal)];

    private IEnumerable<string> OtherCurrencies => Currencies.Codes.Except(PoolCurrencies);

    private bool HasOtherCurrency => _overview is not null && _overview.Pools.Any(pool => pool.Pool.Currency != _overview.Currency);

    private string RatesUsed => _overview is null ? "" : RateText.Of(_overview.Rates, PoolCurrencies, _overview.Currency);

    protected override async Task OnInitializedAsync()
    {
        changes.Changed += OnChanged;

        _overview = await projectionService.GetOverviewAsync(token: DisposalToken);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    private static string Amount(decimal amount, string currency) => new Money(amount, currency).AmountText;

    private static string? Narrow(Column column) => column.IsWide ? "d-none md:d-table-cell" : null;

    // What is held is below zero when the plan allots or spends more than there is.
    private static string? Danger(Column column, OverviewSums sums) => column.CanBeShort && column.Of(sums) < 0 ? "fg-danger" : null;

    private async Task SetCurrencyAsync(ChangeEventArgs change)
    {
        if (change.Value?.ToString() is not { } currency || !Currencies.IsKnown(currency)) return;

        await settingsService.SetSummaryCurrencyAsync(currency, DisposalToken);

        _overview = await projectionService.GetOverviewAsync(token: DisposalToken);
        _picks++;
    }

    // A pool, a plot, the plan or a rate changed, in the sidebar or in the dialog: the event comes from that
    // code, so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        _ = InvokeAsync(async () =>
        {
            _overview = await projectionService.GetOverviewAsync(token: DisposalToken);
            StateHasChanged();
        });
    }

    private sealed record Column(string Title, Func<OverviewSums, decimal> Of, string? Tab, string LeadsTo, bool IsWide = false, bool CanBeShort = false)
    {
        // The months are the page's first tab, which needs no name in the address.
        public string AddressIn(Pool pool) => Tab is null ? $"pools/{pool.Id}" : $"pools/{pool.Id}?tab={Tab}";
    }
}