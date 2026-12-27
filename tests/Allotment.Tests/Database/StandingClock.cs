namespace Allotment.Tests.Database;

/// <summary>
/// A clock that stands still, for the services of a test (<see cref="DatabaseFixture.CreateServicesFor(User, TimeProvider, Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor?)"/>):
/// the day and the month a sum starts from are then the test's and not the day it is run on. Its local time is
/// UTC, whatever the machine's, unless the test gives it a zone, as a server has one of its own.
/// </summary>
public sealed class StandingClock(DateTimeOffset now, TimeZoneInfo? zone = null) : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone => zone ?? TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => now;
}