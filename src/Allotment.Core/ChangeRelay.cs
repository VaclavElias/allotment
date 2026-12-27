namespace Allotment.Core;

/// <summary>
/// Tells a user's other windows what one of them changed (Q38). A window, a circuit, joins with its
/// <see cref="ChangeNotifier"/>: from then on, what that one says of a change made in its window is said by
/// the notifiers of the user's other windows too, as a change from elsewhere
/// (<see cref="ChangeNotice.IsFromElsewhere"/>), and their pages read again as for a change of their own.
/// There is one relay for the app, and the windows are in its memory: a window that another instance of the
/// app serves is told nothing, and neither is another member who sees what changed. Both are sharing's work.
/// </summary>
public sealed class ChangeRelay
{
    private readonly Lock _gate = new();
    private readonly Dictionary<int, List<Window>> _windowsByUser = [];

    /// <summary>
    /// Joins a window to the user's other ones, until what is returned is disposed.
    /// </summary>
    /// <param name="userId">The user whose window it is.</param>
    /// <param name="changes">The window's notifier: what it says is told to the others, and it says what they tell.</param>
    /// <param name="dispatch">
    /// Runs work where the window's components live, as a component's <c>InvokeAsync</c> does: the news comes
    /// from another window's code and is said in this one's.
    /// </param>
    public IDisposable Join(int userId, ChangeNotifier changes, Action<Action> dispatch)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(dispatch);

        var window = new Window(this, userId, changes, dispatch);

        lock (_gate)
        {
            if (!_windowsByUser.TryGetValue(userId, out var windows))
            {
                windows = [];
                _windowsByUser.Add(userId, windows);
            }

            windows.Add(window);
        }

        changes.Changed += window.TellOthers;

        return window;
    }

    // The windows are copied under the lock and told outside it: telling one runs that window's code, which
    // must not hold up whoever joins or leaves meanwhile.
    private void Tell(Window from, ChangeNotice notice)
    {
        List<Window> others;

        lock (_gate)
        {
            if (!_windowsByUser.TryGetValue(from.UserId, out var windows)) return;

            others = windows.Where(window => window != from).ToList();
        }

        foreach (var other in others)
        {
            other.Hear(notice);
        }
    }

    private void Leave(Window window)
    {
        lock (_gate)
        {
            if (!_windowsByUser.TryGetValue(window.UserId, out var windows)) return;

            windows.Remove(window);

            if (windows.Count == 0) _windowsByUser.Remove(window.UserId);
        }
    }

    // One window that joined, for as long as it has not left.
    private sealed class Window : IDisposable
    {
        private readonly ChangeRelay _relay;
        private readonly ChangeNotifier _changes;
        private readonly Action<Action> _dispatch;
        private bool _hasLeft;

        internal Window(ChangeRelay relay, int userId, ChangeNotifier changes, Action<Action> dispatch)
        {
            _relay = relay;
            _changes = changes;
            _dispatch = dispatch;
            UserId = userId;
        }

        internal int UserId { get; }

        public void Dispose()
        {
            if (_hasLeft) return;

            _hasLeft = true;
            _changes.Changed -= TellOthers;
            _relay.Leave(this);
        }

        // What was changed in this window goes to the others. What it was told itself is theirs already, and
        // is not passed on again.
        internal void TellOthers(ChangeNotice notice)
        {
            if (notice.IsFromElsewhere) return;

            _relay.Tell(this, notice.FromElsewhere());
        }

        // A window that left while the news was on its way has nobody to hear it.
        internal void Hear(ChangeNotice notice) => _dispatch(() =>
        {
            if (!_hasLeft) _changes.Notify(notice);
        });
    }
}