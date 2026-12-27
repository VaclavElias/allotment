using Microsoft.Data.SqlClient;

namespace Allotment.Services;

/// <summary>
/// Reads the errors of the database for whoever must not know which database it is.
/// </summary>
public static class DatabaseErrors
{
    /// <summary>
    /// Says whether the error is only a query that was cancelled while it ran. SQL Server's client can report one
    /// this way instead of as a cancelled task: a severe error with no number of its own.
    /// </summary>
    public static bool IsCancelledQuery(Exception exception) => exception is SqlException { Number: 0, Class: 11 };
}