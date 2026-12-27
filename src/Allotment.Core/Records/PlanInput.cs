namespace Allotment.Core;

/// <summary>
/// What "Plan this" sends (D55): the planned line to make, the records it is made of, each as the user saw
/// it, and the words of a record rule for the records that come after, where one is asked for.
/// </summary>
public sealed record PlanInput
{
    public required PlannedLineKind Kind { get; init; }

    public required PlannedLineInput Line { get; init; }

    /// <summary>
    /// The records that pay the line, or are it, once it is made: at least one, each with what it was said
    /// to be when the user saw it.
    /// </summary>
    public required IReadOnlyList<RepeatedRecord> Records { get; init; }

    /// <summary>
    /// The words a rule looks for that leads to the line, one phrase or several with commas between them;
    /// null where no rule is asked for.
    /// </summary>
    public string? RuleText { get; init; }

    /// <summary>
    /// The sentence that says why this cannot be stored, or null where it can: what is wrong with the line,
    /// and then with the rule's words.
    /// </summary>
    public string? Refusal() => Line.Refusal(Kind) ?? (RuleText is null ? null : RecordPattern.Refusal(RuleText));
}