namespace Allotment.Tests.Database;

/// <summary>
/// A database as it was at version 4, the last before the scripts were run over rows, with the rows of
/// <c>version-4-data.sql</c> in it: what a test of an upgrade starts from. The names here are those of that file.
/// </summary>
public static class Version4Data
{
    public const int Version = 4;

    public const string AnnEmail = "ann@example.com";
    public const string BenEmail = "ben@example.com";

    /// <summary>
    /// Creates a database at version 4 that holds the data, for a test to run the later scripts against:
    /// <c>await using var database = await Version4Data.CreateDatabaseAsync();</c>
    /// </summary>
    public static async Task<DatabaseFixture> CreateDatabaseAsync()
    {
        var database = await DatabaseFixture.AtVersionAsync(Version);

        try
        {
            await database.ExecuteAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Database", "version-4-data.sql")));
        }
        catch
        {
            // Nobody else knows of the database yet, so nobody else would drop it.
            await database.DisposeAsync();
            throw;
        }

        return database;
    }

    /// <summary>
    /// The user of an email address, to sign in with <see cref="DatabaseFixture.CreateServicesFor(User, bool)"/>.
    /// Only a database that every script was run against can be asked: the model is that of the newest version.
    /// </summary>
    public static async Task<User> UserAsync(DatabaseFixture database, string email, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(database);

        await using var context = database.CreateContext();

        return await context.Users.AsNoTracking().SingleAsync(user => user.Email == email, token);
    }
}