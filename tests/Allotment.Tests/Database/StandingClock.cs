namespace Allotment.Tests.Database;

/// <summary>
/// A clock that stands still, for the services of a test (<see cref="DatabaseFixture.CreateServicesFor(User, TimeProvider, Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor?)"/>):
/// the day and the month a sum starts from are then the test's and not the day it is run on. Its local time is
/// UTC, whatever the machine's.
/// </summary>
public sealed class StandingClock(DateTimeOffset now) : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => now;
}