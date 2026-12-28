namespace Allotment.Core;

/// <summary>
/// The making of planned lines out of what repeats, on the pool's Records tab: what repeats with no planned
/// line, whether its list is shown, and the repeat a planned line is being made of. One that was picked in
/// the list brings the list back when it is planned or given up, while the list has any left.
/// </summary>
public sealed class RepeatPlanning
{
    private bool _isFromList;

    /// <summary>
    /// What repeats with no planned line, as it was read last.
    /// </summary>
    public IReadOnlyList<Repeat> FoundRepeats { get; private set; } = [];

    /// <summary>
    /// True while the list of what repeats is shown.
    /// </summary>
    public bool IsListShown { get; private set; }

    /// <summary>
    /// The repeat a planned line is being made of, or null.
    /// </summary>
    public Repeat? Planned { get; private set; }

    /// <summary>
    /// Takes what repeats, read anew.
    /// </summary>
    public void Take(IReadOnlyList<Repeat> found)
    {
        ArgumentNullException.ThrowIfNull(found);

        FoundRepeats = found;
    }

    /// <summary>
    /// Shows the list of what repeats.
    /// </summary>
    public void ShowList() => IsListShown = true;

    /// <summary>
    /// The list was closed.
    /// </summary>
    public void HideList() => IsListShown = false;

    /// <summary>
    /// A planned line for one record: where the record is one of several that repeat, the line is made of
    /// them all, and else of the record alone.
    /// </summary>
    public void Plan(RecordSummary record)
    {
        ArgumentNullException.ThrowIfNull(record);

        Planned = FoundRepeats.FirstOrDefault(repeat => repeat.Records.Any(seen => seen.Id == record.Id)) ?? Repeats.Of(record);
        _isFromList = false;
    }

    /// <summary>
    /// A planned line for a repeat that was picked in the list, which closes for it.
    /// </summary>
    public void PlanFromList(Repeat repeat)
    {
        ArgumentNullException.ThrowIfNull(repeat);

        Planned = repeat;
        _isFromList = true;
    }

    /// <summary>
    /// The line was planned or given up: the list comes back where the repeat was picked in it and it has
    /// any left.
    /// </summary>
    public void Stop()
    {
        Planned = null;
        IsListShown = _isFromList && FoundRepeats.Count > 0;
        _isFromList = false;
    }
}