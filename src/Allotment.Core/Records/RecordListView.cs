namespace Allotment.Core;

/// <summary>
/// What the pool's Records tab lists: the records of one month, of every month or those nobody explained yet,
/// which way their money went, what stands in the search box and the plot a link asked for. It is replaced
/// and never changed, so the same view again says the list on the page is still the one wanted.
/// </summary>
public sealed record RecordListView
{
    /// <summary>
    /// The month whose records are listed while <see cref="Shown"/> says one month's are, and the month the
    /// arrows step from.
    /// </summary>
    public Month Month { get; init; }

    /// <summary>
    /// Whether the records of one month are listed, those of every month, or those nobody explained yet.
    /// </summary>
    public RecordsShown Shown { get; init; }

    /// <summary>
    /// Money in alone, money out alone, or both.
    /// </summary>
    public RecordDirection Direction { get; init; }

    /// <summary>
    /// What stands in the search box, as it was typed.
    /// </summary>
    public string Search { get; init; } = "";

    /// <summary>
    /// The plot whose records are listed, by its id, where a link asked for one, until it is let go.
    /// </summary>
    public int? PlotId { get; init; }

    /// <summary>
    /// The planned line whose records are listed, by its id, where a link asked for one, until it is let go.
    /// </summary>
    public int? LineId { get; init; }

    /// <summary>
    /// True where what stands in the search box searches for something.
    /// </summary>
    public bool IsSearching => RecordSearch.IsAny(Search);

    /// <summary>
    /// True where the list holds a part of what <see cref="Shown"/> asks for: what a search found, one
    /// plot's or one line's records, or one way of the money alone.
    /// </summary>
    public bool IsNarrowed => IsSearching || PlotId is not null || LineId is not null || Direction != RecordDirection.Any;

    /// <summary>
    /// True for a list of more than one month, which shows each day with its year.
    /// </summary>
    public bool ShowsYears => Shown != RecordsShown.Month;

    /// <summary>
    /// What the list is asked for.
    /// </summary>
    public RecordFilter Filter => new()
    {
        Month = Shown == RecordsShown.Month ? Month : null,
        IsUnexplained = Shown == RecordsShown.Unexplained,
        Direction = Direction,
        Search = IsSearching ? Search.Trim() : null,
        PlotId = PlotId,
        LineId = LineId
    };

    /// <summary>
    /// The records of one month, with the search and the plot as they are.
    /// </summary>
    public RecordListView OfMonth(Month month) => this with { Month = month, Shown = RecordsShown.Month };

    /// <summary>
    /// What a link asked for, as a total's or a plot's figure does: the search stands in the box as if it
    /// were typed and the plot or the planned line under it, among the records of every month.
    /// </summary>
    public RecordListView Asked(string? search, int? plotId, int? lineId = null) => this with { Shown = RecordsShown.All, Search = search?.Trim() ?? "", PlotId = plotId, LineId = lineId };

    /// <summary>
    /// The records of one account, of every month and of every plot: the search says which, so it can be
    /// typed on, or emptied.
    /// </summary>
    public RecordListView OfAccount(string accountName) => this with { Shown = RecordsShown.All, Search = RecordSearch.AccountTerm(accountName), PlotId = null, LineId = null };

    /// <summary>
    /// What a statement that was read is shown in: the month of its last row, with no search and no plot
    /// that could hide it.
    /// </summary>
    public RecordListView Imported(DateOnly lastDate) => this with { Month = Month.Of(lastDate), Shown = RecordsShown.Month, Search = "", PlotId = null, LineId = null };
}