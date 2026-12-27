namespace Allotment.Web.Components.Shared;

/// <summary>
/// What a dialog says of how a change ended (D53), where it has something to say and stays open with what
/// was typed. A change that is stored, that had nothing to change or that a read-only user asked for says
/// nothing here, and the dialog closes: what the demo refuses is <see cref="DemoRefusal"/>'s to say.
/// </summary>
internal static class ChangeText
{
    internal const string ChangedMeanwhile = "This was changed meanwhile, here or in another window, and nothing was stored. Close this and look again.";

    internal const string Gone = "This is no longer there, or is no longer yours to change.";

    /// <summary>
    /// The sentence to show, or null where there is none and the dialog can close.
    /// </summary>
    internal static string? Of(ChangeResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.Outcome switch
        {
            ChangeOutcome.Refused => result.Refusal,
            ChangeOutcome.ChangedMeanwhile => ChangedMeanwhile,
            ChangeOutcome.Gone => Gone,
            _ => null
        };
    }

    /// <summary>
    /// The sentence to show of a change of several records, which also says how many were left where the
    /// others are stored.
    /// </summary>
    internal static string? OfRecords(ChangeResult result) => Of(result) ?? (result.Left > 0
        ? $"The rest is stored, but {Plural.Of(result.Left, "record was", "records were")} left as before: no longer there, changed meanwhile, or partly given to a plot that is not yours to change."
        : null);

    /// <summary>
    /// Whether the change found that what the page shows is no longer so: changed meanwhile or gone, or, of
    /// several records, some left as they were. Whoever shows the list reads it again behind the dialog,
    /// since the change may be somebody else's, which this window does not hear of.
    /// </summary>
    internal static bool IsBehind(ChangeResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.Outcome is ChangeOutcome.ChangedMeanwhile or ChangeOutcome.Gone || result.Left > 0;
    }
}