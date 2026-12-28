namespace Allotment.Core;

/// <summary>
/// What the save of a dialog does, for every dialog alike (D60): it sends a change once, however often Enter
/// is pressed, keeps what the change said where the dialog must stay open, and says whether the dialog can
/// close. What is sent, and whether it is complete, stays each dialog's own.
/// </summary>
public sealed class ChangeSend
{
    /// <summary>
    /// True while a change is on its way, and after one that was stored: the dialog closes then, and a
    /// further Enter sends nothing.
    /// </summary>
    public bool IsSending { get; private set; }

    /// <summary>
    /// What the last change said where it was not stored as it was sent: a refusal's sentence, that it was
    /// changed meanwhile, or that it is gone. Null before any change, and after one that was stored.
    /// </summary>
    public string? Said { get; private set; }

    /// <summary>
    /// Takes away what was said, as when what it was said of is typed anew.
    /// </summary>
    public void Clear() => Said = null;

    /// <summary>
    /// Sends the change, unless one is on its way, and says whether there is nothing to say of it, which is when the dialog
    /// closes. Where the answer says the dialog is behind (<see cref="ChangeText.IsBehind"/>), whoever shows
    /// the dialog is asked to read again, before the sentence is shown. The sentence is
    /// <see cref="ChangeText.Of"/>'s unless <paramref name="say"/> has one of its own, as a change of several
    /// records has, which says how many were left as before.
    /// </summary>
    public async Task<bool> SendAsync(Func<Task<ChangeResult>> change, Func<Task>? onBehind = null, Func<ChangeResult, string?>? say = null)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (IsSending) return false;

        IsSending = true;
        Said = null;

        var canClose = false;

        try
        {
            var result = await change();

            if (onBehind is not null && ChangeText.IsBehind(result))
            {
                await onBehind();
            }

            Said = (say ?? ChangeText.Of)(result);
            canClose = Said is null;
        }
        finally
        {
            IsSending = canClose;
        }

        return canClose;
    }
}