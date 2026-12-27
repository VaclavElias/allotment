using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Allotment.Tests.Database;

/// <summary>
/// Counts the commands the services of a test send to the database (<see cref="DatabaseFixture.CreateServicesFor(User, IInterceptor)"/>).
/// A test writes down what a call costs, so that a change which adds a command to it says so. It counts what one
/// call of a service sends and not how often a page calls, which only a run of the app shows.
/// </summary>
public sealed class CommandCount : DbCommandInterceptor
{
    private int _sent;

    /// <summary>
    /// Gives how many commands were sent since it was last asked, and starts again at none.
    /// </summary>
    public int Take() => Interlocked.Exchange(ref _sent, 0);

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result) =>
        Counted(result);

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result) =>
        Counted(result);

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result) =>
        Counted(result);

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Counted(result));

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Counted(result));

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Counted(result));

    private T Counted<T>(T result)
    {
        Interlocked.Increment(ref _sent);

        return result;
    }
}