using System.Security.Claims;

namespace Allotment.Services;

/// <summary>
/// Who the services work for in one scope: the user of a circuit, of a request or of a job. Whoever starts the
/// scope says so once, with <see cref="Set"/>, and the services ask here and nowhere else; with nobody set they
/// refuse to work. A change is refused for a user who may only look. A service method that reads asks
/// <see cref="GetId"/>; one that changes something asks <see cref="GetIdForWriting"/>, and one that returns what
/// it made <see cref="GetIdForCreating"/>.
/// </summary>
public class CurrentUser
{
    private int? _userId;

    /// <summary>
    /// Raised when a change was refused because the user is read only, so the shell can say that nothing was saved.
    /// </summary>
    public event Action? ChangeRefused;

    /// <summary>
    /// Whether the user may only look, as the demo's user.
    /// </summary>
    public bool IsReadOnly { get; private set; }

    /// <summary>
    /// Says who this scope works for, from the claims Allotment's cookie carries (<see cref="AllotmentPrincipal"/>).
    /// A principal with nobody signed in says nothing. A scope has one caller: saying the same one again changes
    /// nothing, and another one is refused.
    /// </summary>
    public void Set(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        if (principal.GetUserId() is not { } userId) return;

        var isReadOnly = principal.IsReadOnly();

        if (_userId is not null && (_userId != userId || IsReadOnly != isReadOnly))
        {
            throw new InvalidOperationException("These services work for another user already. Each user's work needs a scope of its own.");
        }

        _userId = userId;
        IsReadOnly = isReadOnly;
    }

    /// <summary>
    /// Returns the user's id. Every query filters on it; there is no query without an owner.
    /// </summary>
    public int GetId() =>
        _userId ?? throw new InvalidOperationException("Nobody is signed in. A page that uses the user's data must require a signed-in user, and a job must say who it works for.");

    /// <summary>
    /// Returns the user's id for a method that changes something, or <c>null</c> for a read-only user, for whom
    /// the method returns without doing anything: <c>if (currentUser.GetIdForWriting() is not { } userId) return;</c>
    /// </summary>
    public int? GetIdForWriting()
    {
        var userId = GetId();

        if (!IsReadOnly) return userId;

        ChangeRefused?.Invoke();

        return null;
    }

    /// <summary>
    /// Returns the user's id for a method that returns what it creates, and so cannot quietly do nothing.
    /// It throws for a read-only user: the controls that create are disabled for one, so only a forged request gets here.
    /// </summary>
    public int GetIdForCreating() =>
        GetIdForWriting() ?? throw new InvalidOperationException("This user is read only, so nothing can be added. Sign in with an account of your own.");
}