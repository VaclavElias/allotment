namespace Allotment.Tests.Database;

/// <summary>
/// A database with one <see cref="Household"/> in it, made before the first test of a class. The tests that
/// share it only read: a test that changes something makes a household of its own.
/// </summary>
public sealed class HouseholdDatabase : IAsyncLifetime
{
    private readonly DatabaseFixture _database = new();
    private Household? _household;

    public Household Household => _household ?? throw new InvalidOperationException("The household is made before the first test: InitializeAsync has not run.");

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();

        try
        {
            _household = await Household.CreateAsync(_database, TestContext.Current.CancellationToken);
        }
        catch
        {
            // A fixture that failed to start is not disposed, so the database goes here.
            await _database.DisposeAsync();
            throw;
        }
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();
}