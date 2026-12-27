namespace Allotment.Core;

/// <summary>
/// What <see cref="ChangeNotifier"/> says of one change (D54): its kinds, since one change can be of the plan
/// and of the records at once, and the pools it touched. What is a pool's alone, its records, its counts and
/// its record rules, asks <see cref="MayConcern"/>; what shows the months ahead reads again on any change of
/// the plan, whatever the pool, since a commitment of one pool moves what a rule of a second gives. A change
/// the user made in another window is said here too (<see cref="IsFromElsewhere"/>).
/// </summary>
public sealed class ChangeNotice
{
    private readonly HashSet<DataChange> _kinds;
    private readonly HashSet<int> _poolIds;

    public ChangeNotice(IEnumerable<DataChange> kinds, IEnumerable<int> poolIds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentNullException.ThrowIfNull(poolIds);

        _kinds = [.. kinds];
        _poolIds = [.. poolIds];

        if (_kinds.Count == 0)
        {
            throw new ArgumentException("A notice says at least one kind of change.", nameof(kinds));
        }
    }

    private ChangeNotice(ChangeNotice notice, bool isFromElsewhere)
    {
        _kinds = notice._kinds;
        _poolIds = notice._poolIds;
        IsFromElsewhere = isFromElsewhere;
    }

    /// <summary>
    /// What of the user's data changed.
    /// </summary>
    public IReadOnlyCollection<DataChange> Kinds => _kinds;

    /// <summary>
    /// The pools the change touched: the pool of what changed, and the pools of the plots it gave to or took
    /// from. It is empty where the change is not of particular pools or does not say them yet, as a rename:
    /// any pool may be concerned then (<see cref="MayConcern"/>).
    /// </summary>
    public IReadOnlyCollection<int> PoolIds => _poolIds;

    /// <summary>
    /// The user made the change in another window, and <see cref="ChangeRelay"/> says it in this one. A page
    /// reads again as for a change of its own, and a window does not pass on what it was told.
    /// </summary>
    public bool IsFromElsewhere { get; }

    /// <summary>
    /// A notice of one kind, of the pools named, or of any pool where none is.
    /// </summary>
    public static ChangeNotice Of(DataChange kind, params int[] poolIds) => new(new[] { kind }, poolIds);

    /// <summary>
    /// The same notice, as the user's other windows are told it.
    /// </summary>
    public ChangeNotice FromElsewhere() => new(this, isFromElsewhere: true);

    public bool Is(DataChange kind) => _kinds.Contains(kind);

    /// <summary>
    /// Whether the change is of any of these kinds.
    /// </summary>
    public bool IsAny(params DataChange[] kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);

        return Array.Exists(kinds, _kinds.Contains);
    }

    /// <summary>
    /// Whether the change may be of this pool: it names the pool, or it names none.
    /// </summary>
    public bool MayConcern(int poolId) => _poolIds.Count == 0 || _poolIds.Contains(poolId);
}