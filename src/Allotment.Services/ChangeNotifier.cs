namespace Allotment.Services;

/// <summary>
/// Says, within one user's circuit, that the user's data changed: a service notifies after it stored a change,
/// and a component that shows what changed listens and loads again. It is raised from the service's code,
/// so a component goes back through its renderer (<c>InvokeAsync</c>) before it touches its state.
/// </summary>
public sealed class ChangeNotifier
{
    public event Action<DataChange>? Changed;

    internal void Notify(DataChange change) => Changed?.Invoke(change);
}