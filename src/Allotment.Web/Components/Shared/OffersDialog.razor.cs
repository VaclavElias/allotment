namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that shows the planned lines offered to records (D49) and explains with them the records the user
/// leaves ticked. A record that somebody explained meanwhile keeps what was said of it, and the dialog says
/// how many were left so. Whoever shows it takes it away when <see cref="OnClosed"/> is raised; the change
/// reaches the pages as <see cref="DataChange.Records"/>.
/// </summary>
public partial class OffersDialog(ExplainingService explainingService) : CancellableComponent
{
    private ModalDialog? _dialog;
    private readonly HashSet<int> _ticked = [];
    private bool _isSaving;
    private string? _said;

    /// <summary>
    /// The offers, as <see cref="RecordQueries.GetLineOffersAsync"/> gave them.
    /// </summary>
    [Parameter, EditorRequired]
    public required IReadOnlyList<RecordOffer> Offers { get; set; }

    /// <summary>
    /// Raised where the save found that what the page shows is no longer so, changed meanwhile or gone:
    /// whoever shows the list reads it again behind the dialog.
    /// </summary>
    [Parameter]
    public EventCallback OnChangedMeanwhile { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    // The ticks are set once, so a parent that renders again does not undo what was unticked.
    protected override void OnInitialized() => _ticked.UnionWith(Offers.Where(offer => offer.IsSure).Select(offer => offer.RecordId));

    private void TickAll() => _ticked.UnionWith(Offers.Select(offer => offer.RecordId));

    private void Toggle(int recordId)
    {
        if (!_ticked.Remove(recordId))
        {
            _ticked.Add(recordId);
        }
    }

    // A second click while the first is being stored accepts nothing twice.
    private async Task AcceptAsync()
    {
        if (_isSaving || _ticked.Count == 0) return;

        _isSaving = true;

        var accepted = Offers.Where(offer => _ticked.Contains(offer.RecordId)).ToDictionary(offer => offer.RecordId, offer => offer.LineId);

        // A change the user made takes no token: it is stored whatever page is shown by then.
        var result = await explainingService.ExplainByLinesAsync(accepted);

        // What was changed by somebody this page did not hear of is read again behind the dialog.
        if (ChangeText.IsBehind(result)) await OnChangedMeanwhile.InvokeAsync();

        // The offers are of the list as it was: what was left is said, and the dialog is closed by hand.
        if (result.Left > 0)
        {
            _said = result.IsStored
                ? $"The rest is stored, but {Plural.Of(result.Left, "record was", "records were")} left as before: somebody said something of {(result.Left == 1 ? "it" : "them")} meanwhile, or {(result.Left == 1 ? "it is" : "they are")} no longer there."
                : "Nothing was stored: somebody said something of these records meanwhile, or they are no longer there.";
            _ticked.Clear();
            return;
        }

        await CloseAsync();
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}