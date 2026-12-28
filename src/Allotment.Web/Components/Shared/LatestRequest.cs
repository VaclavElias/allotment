namespace Allotment.Web.Components.Shared;

/// <summary>
/// The loads a component asks for, counted, so that it takes in only the answer to its last one (D58). Two
/// loads that overlap can answer in the other order, and the older answer would then stay on the screen. What
/// asks in one go, as two notices of one change, is one load. A component has one for each thing that is
/// refreshed on its own: it loads into locals, asks <see cref="IsLatest"/>, and only then sets its fields. A
/// load that reads a second time, with what the first answer said, asks again after it.
/// </summary>
public sealed class LatestRequest
{
    private int _count;

    /// <summary>
    /// Asks for a load and gives its number, or null when another was asked for in the same go: that one loads.
    /// </summary>
    public async Task<int?> BeginAsync()
    {
        var request = ++_count;

        // Whatever else asks in this go has asked by the time the work goes on.
        await Task.Yield();

        return request == _count ? request : null;
    }

    /// <summary>
    /// Whether no load was asked for since this one: only then is its answer the newest.
    /// </summary>
    public bool IsLatest(int request) => request == _count;
}