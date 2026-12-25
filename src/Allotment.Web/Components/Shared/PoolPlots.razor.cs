namespace Allotment.Web.Components.Shared;

/// <summary>
/// The plots of a pool, on its page: a plot is added, and each is recoloured, renamed and deleted from its row,
/// through <see cref="PlotService"/>. The page hands over the pool loaded anew after every change.
/// </summary>
public partial class PoolPlots(PlotService plotService) : CancellableComponent
{
    private bool _isAdding;
    private int? _renamingId;
    private int? _deletingId;
    private DeletionCounts _counts;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    [Parameter, EditorRequired]
    public required Pool Pool { get; set; }

    private Task AddAsync(string name) => plotService.CreateAsync(Pool.Id, name, DisposalToken);

    private Task SetColourAsync(int plotId, Colour? colour) => plotService.SetColourAsync(plotId, colour, DisposalToken);

    private void Rename(int plotId)
    {
        _renamingId = plotId;
        _deletingId = null;
    }

    private async Task RenameAsync(int plotId, string name)
    {
        await plotService.RenameAsync(plotId, name, DisposalToken);
        _renamingId = null;
    }

    // The question says what goes with the plot, so that is counted before it is asked.
    private async Task AskDeleteAsync(int plotId)
    {
        _counts = await plotService.GetDeletionCountsAsync(plotId, DisposalToken) ?? default;
        _deletingId = plotId;
        _renamingId = null;
    }

    private async Task DeleteAsync(int plotId)
    {
        await plotService.DeleteAsync(plotId, DisposalToken);
        _deletingId = null;
    }
}