namespace Allotment.Core;

/// <summary>
/// What a user says a record is (D44): the planned line it pays or is, the plots it is given to, the pool's
/// income, a transfer between the user's own accounts, or nothing, which takes back what was said. It can
/// ask for a record rule that says the same of the records that come after (<see cref="RuleText"/>).
/// </summary>
public sealed record ExplanationInput
{
    public required RecordExplanation Explanation { get; init; }

    /// <summary>
    /// The planned line, where <see cref="Explanation"/> is <see cref="RecordExplanation.Line"/>.
    /// </summary>
    public int? PlannedLineId { get; init; }

    /// <summary>
    /// The plots with their parts, where <see cref="Explanation"/> is <see cref="RecordExplanation.Plots"/>.
    /// </summary>
    public IReadOnlyList<RecordShareInput> Shares { get; init; } = [];

    /// <summary>
    /// The words a record rule of the records' pool looks for, one phrase or several with commas between
    /// them, where a rule is asked for that leads where this says: to the line, to the one plot, to income
    /// or to a transfer. The rule is about money in where every record is, about money out where every
    /// record is, and about both otherwise. Null where no rule is asked for.
    /// </summary>
    public string? RuleText { get; init; }

    /// <summary>
    /// Income, a transfer, or nothing said.
    /// </summary>
    public static ExplanationInput Of(RecordExplanation explanation) => new() { Explanation = explanation };

    public static ExplanationInput Line(int lineId) => new() { Explanation = RecordExplanation.Line, PlannedLineId = lineId };

    public static ExplanationInput Plots(params RecordShareInput[] shares) => new() { Explanation = RecordExplanation.Plots, Shares = shares };

    /// <summary>
    /// The sentence that says why this cannot be stored, or null where it can: what is wrong with the words
    /// of the rule that is asked for.
    /// </summary>
    public string? Refusal() => RuleText is null ? null : RecordPattern.Refusal(RuleText);

    /// <summary>
    /// Refuses what cannot be an explanation, which no dialog sends: a line with no line, plots with none,
    /// with one twice or with parts that are not above zero, a line or plots where neither is said, and a
    /// rule that would lead nowhere or to several plots.
    /// </summary>
    internal void Check()
    {
        var isWhole = Explanation switch
        {
            RecordExplanation.Line => PlannedLineId is not null && Shares.Count == 0,
            RecordExplanation.Plots => PlannedLineId is null
                && Shares.Count > 0
                && Shares.All(share => share.Parts > 0)
                && Shares.Select(share => share.PlotId).Distinct().Count() == Shares.Count,
            _ => PlannedLineId is null && Shares.Count == 0
        };

        if (!isWhole)
        {
            throw new ArgumentException("A record that pays a line names the line, and one that is given to plots names each plot once, with parts above zero.");
        }

        if (RuleText is not null && (Explanation == RecordExplanation.None || Shares.Count > 1))
        {
            throw new ArgumentException("A rule leads to a planned line, to one plot, to income or to a transfer.");
        }
    }
}