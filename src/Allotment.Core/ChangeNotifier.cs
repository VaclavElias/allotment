namespace Allotment.Core;

/// <summary>
/// Says, within one user's circuit, that the user's data changed: a service notifies once after it stored a
/// change, with a <see cref="ChangeNotice"/>, and a component that shows what changed listens, picks the
/// kinds and the pool it shows and loads again. It is raised from the service's code, so a component goes
/// back through its renderer (<c>InvokeAsync</c>) before it touches its state. What the user changed in
/// another window is said here too, as a change from elsewhere, once the circuit has joined the
/// <see cref="ChangeRelay"/>.
/// </summary>
public sealed class ChangeNotifier
{
    public event Action<ChangeNotice>? Changed;

    /// <summary>
    /// A change of one kind that does not say its pools: every pool may be concerned.
    /// </summary>
    internal void Notify(DataChange kind) => Notify(ChangeNotice.Of(kind));

    /// <summary>
    /// A change of one kind, of the one pool it touched.
    /// </summary>
    internal void Notify(DataChange kind, int poolId) => Notify(ChangeNotice.Of(kind, poolId));

    /// <summary>
    /// A change of one kind, of the pools it touched.
    /// </summary>
    internal void Notify(DataChange kind, IEnumerable<int> poolIds) => Notify(new ChangeNotice(new[] { kind }, poolIds));

    /// <summary>
    /// A change of several kinds at once, as a delete that takes the plan's rows and the records' explanations
    /// with it, of the pools it touched, or of any pool where none is named.
    /// </summary>
    internal void Notify(IEnumerable<DataChange> kinds, params int[] poolIds) => Notify(new ChangeNotice(kinds, poolIds));

    internal void Notify(ChangeNotice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);

        Changed?.Invoke(notice);
    }
}