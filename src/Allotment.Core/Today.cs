namespace Allotment.Core;

/// <summary>
/// The day it is, asked in one place (D57): the day of the zone the app is set to, or of the server's own zone
/// where none is said. Whatever plans or records by the day asks here, a component too, and nothing works the
/// day out from the clock by itself. An operation that needs the day twice, or the day and its month, asks once
/// and keeps the answer, so that midnight cannot come between the two. When a row was written is an instant,
/// in UTC, and comes from <see cref="TimeProvider"/> as before.
/// </summary>
public sealed class Today(TimeProvider timeProvider, TimeZoneInfo? zone = null)
{
    /// <summary>
    /// The day it is now.
    /// </summary>
    public DateOnly Date => DateOf(timeProvider.GetUtcNow());

    /// <summary>
    /// The month it is now: the month of <see cref="Date"/>.
    /// </summary>
    public Month Month => Month.Of(Date);

    /// <summary>
    /// The day a row was written on, from the UTC instant it keeps.
    /// </summary>
    public DateOnly DateOf(DateTime writtenAt) => DateOf(new DateTimeOffset(DateTime.SpecifyKind(writtenAt, DateTimeKind.Utc)));

    private DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone ?? timeProvider.LocalTimeZone).DateTime);
}