namespace Allotment.Web.Components.Shared;

/// <summary>
/// A dialog that shows the planned lines offered to records (D49) and explains with them the records the user
/// leaves ticked. Whoever shows it takes it away when <see cref="OnClosed"/> is raised; the change reaches the
/// pages as <see cref="DataChange.Records"/>.
/// </summary>
public partial class OffersDialog(RecordService recordService) : CancellableComponent
{
    private ModalDialog? _dialog;
    private readonly HashSet<int> _ticked = [];
    private bool _isSaving;

    /// <summary>
    /// The offers, as <see cref="RecordService.GetLineOffersAsync"/> gave them.
    /// </summary>
    [Parameter, EditorRequired]
    public required IReadOnlyList<RecordOffer> Offers { get; set; }

    [Parameter]
    public EventCallback OnClosed { get; set; }

    // The ticks are set once, so a parent that renders again does not undo what was unticked.
    protected override void OnInitialized() => _ticked.UnionWith(Offers.Where(offer => offer.IsSure).Select(offer => offer.Record.Id));

    private void TickAll() => _ticked.UnionWith(Offers.Select(offer => offer.Record.Id));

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

        var accepted = Offers.Where(offer => _ticked.Contains(offer.Record.Id)).ToDictionary(offer => offer.Record.Id, offer => offer.Line.Id);
        await recordService.ExplainByLinesAsync(accepted, DisposalToken);

        await CloseAsync();
    }

    private Task CloseAsync() => _dialog?.CloseAsync() ?? Task.CompletedTask;
}