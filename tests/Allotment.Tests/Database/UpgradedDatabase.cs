namespace Allotment.Tests.Database;

/// <summary>
/// A database that was at version 4 with data in it (<see cref="Version4Data"/>) and was then taken through every
/// later script, as a database in use is. The tests that share it only read it.
/// </summary>
public sealed class UpgradedDatabase : IAsyncLifetime
{
    private DatabaseFixture? _database;
    private DatabaseSnapshot? _before;
    private DatabaseSnapshot? _after;

    public DatabaseFixture Database => _database ?? throw NotBuilt();

    /// <summary>
    /// What the database held at version 4, before any later script.
    /// </summary>
    public DatabaseSnapshot Before => _before ?? throw NotBuilt();

    /// <summary>
    /// What it held once every script had run.
    /// </summary>
    public DatabaseSnapshot After => _after ?? throw NotBuilt();

    public async ValueTask InitializeAsync()
    {
        var token = TestContext.Current.CancellationToken;

        _database = await Version4Data.CreateDatabaseAsync();

        try
        {
            _before = await DatabaseSnapshot.TakeAsync(_database, token);

            await _database.UpgradeAsync();
            _after = await DatabaseSnapshot.TakeAsync(_database, token);
        }
        catch
        {
            // A script that fails on the data fails here: the database goes before the error is passed on.
            await _database.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_database is not null) await _database.DisposeAsync();
    }

    private static InvalidOperationException NotBuilt() => new("The upgraded database is built before the first test: InitializeAsync has not run.");
}