using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// What a user says of a record rule (D45): the text a description must contain, which way the money goes,
/// and where the rule leads, to a planned line of its pool, to one plot, to income or to a transfer.
/// </summary>
public sealed record RecordRuleInput
{
    public required string Contains { get; init; }

    public RecordDirection Direction { get; init; }

    public required RecordExplanation Explanation { get; init; }

    public int? PlannedLineId { get; init; }

    public int? PlotId { get; init; }
}