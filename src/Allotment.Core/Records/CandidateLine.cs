namespace Allotment.Core;

/// <summary>
/// A planned line as <see cref="LineOffers"/> and <see cref="Repeats"/> look at it, read for them alone: what
/// it is called, which way it goes, its amount and when it falls.
/// </summary>
/// <param name="Id">The line's id.</param>
/// <param name="Name">What the line is called.</param>
/// <param name="Kind">An income, which money in can be, or a commitment, which money out can pay.</param>
/// <param name="Amount">The line's amount each time it falls, in its own currency.</param>
/// <param name="Schedule">When the line falls.</param>
public sealed record CandidateLine(int Id, string Name, PlannedLineKind Kind, Money Amount, Schedule Schedule);