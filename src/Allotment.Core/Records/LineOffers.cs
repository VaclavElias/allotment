namespace Allotment.Core;

/// <summary>
/// Finds the planned line a record most likely pays, or is (D49): the same direction, the same currency, the
/// amount the same or close, and the day near one the line falls on. It is offered and never applied here.
/// </summary>
public static class LineOffers
{
    /// <summary>
    /// How many days a record may be from a day its line falls on: half a month, since a plan often says the
    /// 1st of a bill the bank takes on the 16th. A line of every month is so always near; one of every year
    /// is offered only around its day.
    /// </summary>
    public const int DaysApart = 16;

    /// <summary>
    /// How far a record's amount may be from its line's, as a part of the line's: a tenth.
    /// </summary>
    public const decimal Closeness = 0.1m;

    /// <summary>
    /// The line a record of this day and this amount, in an account of this currency, looks like the payment
    /// of, among the lines of its pool; null when none is near or when two are as near as each other. A line
    /// is taken to have fallen before its first date as it does after it, so the records of the months
    /// before a plan starts are offered its lines too; a line that falls on a day counts before one that would have.
    /// </summary>
    public static LineOffer? For(DateOnly date, decimal amount, string currency, IEnumerable<CandidateLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var kind = amount > 0 ? PlannedLineKind.Income : PlannedLineKind.Commitment;
        var paid = Math.Abs(amount);

        var near = new List<(CandidateLine Line, decimal Difference, bool IsBeforeItStarts, int Days)>();

        foreach (var line in lines.Where(line => line.Kind == kind && line.Amount.Currency == currency && line.Amount.Amount > 0))
        {
            var difference = Math.Abs(line.Amount.Amount - paid);

            if (difference > line.Amount.Amount * Closeness) continue;

            if (NearestDay(line.Schedule, date) is not { } nearest || nearest.Days > DaysApart) continue;

            near.Add((line, difference, nearest.IsBeforeItStarts, nearest.Days));
        }

        if (near.Count == 0) return null;

        var ordered = near.OrderBy(found => found.Difference).ThenBy(found => found.IsBeforeItStarts).ThenBy(found => found.Days).ToList();
        var best = ordered[0];

        // Two lines of one amount: the nearer day is likely and not sure, and the same day says nothing.
        var hasRival = ordered.Count > 1 && ordered[1].Difference == best.Difference && ordered[1].IsBeforeItStarts == best.IsBeforeItStarts;

        if (hasRival && ordered[1].Days == best.Days) return null;

        return new LineOffer(best.Line, best.Difference == 0 && !hasRival);
    }

    /// <summary>
    /// The records that look like the payment of a line, each with its line, in the order they came. Only a
    /// record nobody said anything of is offered one. Where two records of one month are offered the same
    /// line, neither is sure: the line is paid once.
    /// </summary>
    public static IReadOnlyList<(CandidateRecord Record, LineOffer Offer)> Among(IEnumerable<CandidateRecord> records, IEnumerable<CandidateLine> lines)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(lines);

        var known = lines.ToList();
        var offers = new List<(CandidateRecord Record, LineOffer Offer)>();

        foreach (var record in records.Where(record => RecordExplaining.IsOpen(record.Explanation, record.Amount)))
        {
            if (For(record.Date, record.Amount, record.Currency, known) is { } offer)
            {
                offers.Add((record, offer));
            }
        }

        var crowded = offers
            .GroupBy(found => (found.Offer.Line.Id, Month.Of(found.Record.Date)))
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet();

        return [.. offers.Select(found => crowded.Contains((found.Offer.Line.Id, Month.Of(found.Record.Date))) ? (found.Record, found.Offer with { IsSure = false }) : found)];
    }

    // How many days lie between the date and the nearest day the line falls on or, before its first date,
    // would have fallen on; null when it has ended long before.
    private static (int Days, bool IsBeforeItStarts)? NearestDay(Schedule line, DateOnly date)
    {
        if (line.IntervalMonths == 0) return (Math.Abs(date.DayNumber - line.StartsOn.DayNumber), false);

        var first = Month.Of(line.StartsOn);
        var months = first.MonthsUntil(Month.Of(date));
        var steps = (int)Math.Floor((double)months / line.IntervalMonths);
        (int Days, bool IsBeforeItStarts)? nearest = null;

        for (var step = steps - 1; step <= steps + 1; step++)
        {
            var falls = first.AddMonths(step * line.IntervalMonths).Day(line.StartsOn.Day);

            if (line.EndsOn is { } endsOn && falls > endsOn) continue;

            var days = Math.Abs(date.DayNumber - falls.DayNumber);

            if (nearest is null || days < nearest.Value.Days)
            {
                nearest = (days, falls < line.StartsOn);
            }
        }

        return nearest;
    }
}