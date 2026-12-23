namespace Allotment.Services;

/// <summary>
/// What a user says a record is (D44): the planned line it pays or is, the plots it is given to, the pool's
/// income, a transfer between the user's own accounts, or nothing, which takes back what was said.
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
    /// Income, a transfer, or nothing said.
    /// </summary>
    public static ExplanationInput Of(RecordExplanation explanation) => new() { Explanation = explanation };

    public static ExplanationInput Line(int lineId) => new() { Explanation = RecordExplanation.Line, PlannedLineId = lineId };

    public static ExplanationInput Plots(params RecordShareInput[] shares) => new() { Explanation = RecordExplanation.Plots, Shares = shares };

    /// <summary>
    /// Refuses what cannot be an explanation: a line with no line, plots with none, with one twice or with
    /// parts that are not above zero, and a line or plots where neither is said.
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
    }
}