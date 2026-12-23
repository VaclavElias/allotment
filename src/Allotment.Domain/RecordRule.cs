using Allotment.Domain.Records;

namespace Allotment.Domain;

/// <summary>
/// A pool's memory of where a description goes: a record whose description contains the rule's text is
/// explained as the rule says.
/// </summary>
public class RecordRule
{
    public const int ContainsMaxLength = 200;

    public int Id { get; set; }

    public int PoolId { get; set; }

    public Pool? Pool { get; set; }

    /// <summary>
    /// The text a record's description must contain, whatever the case.
    /// </summary>
    public required string Contains { get; set; }

    /// <summary>
    /// Whether the rule is about money in, about money out or about both.
    /// </summary>
    public RecordDirection Direction { get; set; }

    /// <summary>
    /// What a record the rule finds is. A rule never leaves a record unexplained.
    /// </summary>
    public RecordExplanation Explanation { get; set; }

    /// <summary>
    /// The planned line the rule leads to, where <see cref="Explanation"/> is <see cref="RecordExplanation.Line"/>.
    /// </summary>
    public int? PlannedLineId { get; set; }

    public PlannedLine? Line { get; set; }

    /// <summary>
    /// The plot the whole record is given to, where <see cref="Explanation"/> is <see cref="RecordExplanation.Plots"/>.
    /// </summary>
    public int? PlotId { get; set; }

    public Plot? Plot { get; set; }

    /// <summary>
    /// The rule's place among its pool's rules: the lowest that finds a record explains it.
    /// </summary>
    public int Position { get; set; }

    /// <summary>
    /// What the rule looks for, which says whether it finds a record.
    /// </summary>
    public RecordPattern Pattern => new(Contains, Direction);
}