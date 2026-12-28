namespace Allotment.Web.Components.Shared;

/// <summary>
/// The wait for typing to stop before a list follows what was typed, so a word is not asked for letter by
/// letter. Each key typed begins a wait of its own, and only the last one is answered.
/// </summary>
public sealed class TypingPause(TimeSpan delay)
{
    private int _waits;

    /// <summary>
    /// Waits, and says whether the list should follow now: false where another key was typed meanwhile, where
    /// the list was asked for another way (<see cref="Cancel"/>), or where the page is gone.
    /// </summary>
    public async Task<bool> WaitAsync(CancellationToken token)
    {
        var wait = ++_waits;

        try
        {
            await Task.Delay(delay, token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        return wait == _waits;
    }

    /// <summary>
    /// What is being waited for is no longer wanted: the list was asked for another way meanwhile.
    /// </summary>
    public void Cancel() => _waits++;
}