namespace Allotment.Domain.Records;

/// <summary>
/// What the plan said one planned income would bring and what the records say it brought.
/// </summary>
/// <param name="LineId">The planned line's id.</param>
/// <param name="Amount">What the line said of the months, and what the records that were said to be it add up to.</param>
public sealed record ComparedIncome(int LineId, ComparedAmount Amount);