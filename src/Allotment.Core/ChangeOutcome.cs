namespace Allotment.Core;

/// <summary>
/// How a change the user asked for ended (D53).
/// </summary>
public enum ChangeOutcome
{
    /// <summary>
    /// The change is stored.
    /// </summary>
    Stored,

    /// <summary>
    /// Nothing was written: what was asked for is stored already.
    /// </summary>
    Unchanged,

    /// <summary>
    /// What was asked for cannot be stored, and <see cref="ChangeResult.Refusal"/> says why, for the user.
    /// </summary>
    Refused,

    /// <summary>
    /// What the change was made of is no longer as the user saw it, and nothing was written: the user looks
    /// again and decides.
    /// </summary>
    ChangedMeanwhile,

    /// <summary>
    /// The row is no longer there, or is not the user's to change; or the same of something the change
    /// names. Which of them is not said.
    /// </summary>
    Gone,

    /// <summary>
    /// The user may only look, as the demo's user.
    /// </summary>
    ReadOnly
}