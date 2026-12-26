using Allotment.Domain.Records;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// The plots of a pool, on its page, by name: a plot is added, and each is recoloured, renamed and deleted from
/// its row, through <see cref="PlotService"/>, and says what uses it. The page hands over the pool loaded anew
/// after every change of the pool or the plan, and what uses the plots is counted again with it.
/// </summary>
public partial class PoolPlots(PlotService plotService) : CancellableComponent
{
    private bool _isAdding;
    private int? _renamingId;
    private int? _deletingId;
    private DeletionCounts _counts;

    // What uses each plot, and the pool it was counted for: nothing is said until it is counted.
    private Dictionary<int, PlotUse>? _uses;
    private Pool? _countedFor;

    [CascadingParameter(Name = ReadOnlyUser.CascadeName)]
    private bool IsReadOnly { get; set; }

    [Parameter, EditorRequired]
    public required Pool Pool { get; set; }

    // By name, as a list that is looked through is: the Months tab keeps the order the plots were added in.
    private IEnumerable<Plot> Plots => Pool.Plots.OrderBy(plot => plot.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(plot => plot.Id);

    protected override async Task OnParametersSetAsync()
    {
        if (ReferenceEquals(_countedFor, Pool)) return;

        _countedFor = Pool;
        _uses = await plotService.GetUsesAsync(Pool.Id, DisposalToken);
    }

    // What uses a plot, in words: only what there is of it, and a plot nothing uses says so. Its records come
    // after, as a link, so the words end with the dot that stands before them.
    private string? UseOf(int plotId)
    {
        if (_uses is null) return "\u00A0";

        if (!_uses.TryGetValue(plotId, out var use) || use.IsNone) return "Not used yet";

        List<string> parts = [];

        if (use.Commitments > 0)
        {
            parts.Add(Plural.Of(use.Commitments, "commitment", "commitments"));
        }

        if (use.Allotments > 0)
        {
            parts.Add(Plural.Of(use.Allotments, "allotment", "allotments"));
        }

        if (use.Records > 0)
        {
            parts.Add("");
        }

        return string.Join(" \u00B7 ", parts);
    }

    // How many records a plot has, in words, where it has any.
    private string? RecordsOf(int plotId) =>
        _uses is not null && _uses.TryGetValue(plotId, out var use) && use.Records > 0 ? Plural.Of(use.Records, "record", "records") : null;

    // The Records tab with the search for a plot's records, of every month.
    private string RecordsAddressOf(Plot plot) =>
        $"{PoolTabs.AddressOf(Pool.Id, PoolTabs.Records)}&find={Uri.EscapeDataString(RecordSearch.PlotTerm(plot.Name))}";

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