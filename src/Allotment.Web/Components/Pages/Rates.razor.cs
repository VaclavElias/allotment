using System.Globalization;
using Allotment.Web.Components.Shared;

namespace Allotment.Web.Components.Pages;

/// <summary>
/// The rates of the currencies the signed-in user's plan uses: the latest reference rate of each, and the
/// user's own planning rate beside it, to set or clear.
/// </summary>
public partial class Rates(RateService rateService, ChangeNotifier changes) : CancellableComponent
{
    private List<CurrencyRate>? _rates;
    private string? _editing;
    private decimal? _typed;

    protected override async Task OnInitializedAsync()
    {
        changes.Changed += OnChanged;

        _rates = await rateService.GetRatesAsync(DisposalToken);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing) changes.Changed -= OnChanged;

        base.Dispose(isDisposing);
    }

    private static string Number(decimal rate) => rate.ToString("0.######", CultureInfo.InvariantCulture);

    private static string ReferenceText(CurrencyRate rate) => rate is { Rate: { } reference, Date: { } date }
        ? $"1 EUR = {Number(reference)} {rate.Currency}, the reference rate of {ScheduleText.Date(date)}"
        : "No reference rate has been fetched yet, so a total needs a planning rate.";

    // The box starts with the rate in use, which is what most changes start from.
    private void Edit(CurrencyRate rate)
    {
        _editing = rate.Currency;
        _typed = rate.InUse;
    }

    private async Task SaveAsync(CurrencyRate rate)
    {
        if (_typed is not > 0) return;

        await rateService.SetPlanningRateAsync(rate.Currency, _typed.Value, DisposalToken);
        _editing = null;
    }

    private Task ClearAsync(CurrencyRate rate) => rateService.ClearPlanningRateAsync(rate.Currency, DisposalToken);

    // A rate changed, or what uses a currency did: the event comes from that code, so go back through the renderer.
    private void OnChanged(DataChange change)
    {
        if (change is not (DataChange.Rates or DataChange.Plan or DataChange.Pools)) return;

        _ = InvokeAsync(async () =>
        {
            _rates = await rateService.GetRatesAsync(DisposalToken);
            StateHasChanged();
        });
    }
}