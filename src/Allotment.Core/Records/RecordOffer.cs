namespace Allotment.Core;

/// <summary>
/// A record with the planned line it looks like the payment of (D49): offered, and applied only when the user
/// accepts it. It is sure when the amounts are the same and no other record of the month is offered the line.
/// </summary>
/// <param name="RecordId">The record.</param>
/// <param name="Date">The record's day.</param>
/// <param name="Description">What the bank said of the record.</param>
/// <param name="Amount">The record's amount, in the currency of its account.</param>
/// <param name="LineId">The line it is offered.</param>
/// <param name="LineName">The line's name.</param>
/// <param name="Planned">What the line plans, above zero.</param>
/// <param name="IsSure">Whether nothing speaks against it.</param>
public sealed record RecordOffer(int RecordId, DateOnly Date, string Description, Money Amount, int LineId, string LineName, Money Planned, bool IsSure);