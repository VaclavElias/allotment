using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Data.SqlClient;
using Allotment.Infrastructure;

namespace Allotment.Tests.Database;

/// <summary>
/// Creates a database of its own on LocalDB from the scripts under <c>sql/</c>, and drops it when the tests are done.
/// The development database is never touched.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    // LocalDB by default; ALLOTMENT_TEST_SQL_SERVER names another server, for a session that cannot reach LocalDB by its name.
    private static readonly string _server =
        $"Server={Environment.GetEnvironmentVariable("ALLOTMENT_TEST_SQL_SERVER") ?? @"(localdb)\MSSQLLocalDB"};Trusted_Connection=True;TrustServerCertificate=True";

    private readonly string _databaseName = $"Allotment_Test_{Guid.NewGuid():N}";

    /// <summary>
    /// The server the tests' databases are on, with no database named: for a test that builds one of its own.
    /// </summary>
    public static string Server => _server;

    public string ConnectionString => $"{_server};Database={_databaseName}";

    public AllotmentDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AllotmentDbContext>().UseSqlServer(ConnectionString).Options;

        return new AllotmentDbContext(options);
    }

    /// <summary>
    /// Builds Allotment's services over this database, registered as the web project registers them.
    /// </summary>
    public ServiceProvider CreateServices() => new ServiceCollection().AddLogging().AddAllotmentServices(ConnectionString).BuildServiceProvider();

    /// <summary>
    /// Creates a user, as a first sign-in does, and builds the services with that user signed in.
    /// </summary>
    public async Task<(ServiceProvider Services, User User)> CreateServicesForNewUserAsync(CancellationToken token)
    {
        var key = Guid.NewGuid().ToString("N");
        User user;

        await using (var services = CreateServices())
        {
            var login = new ExternalLogin("test", key, $"User {key}", $"{key}@example.com", null);
            user = await services.GetRequiredService<UserService>().SignInAsync(login, token);
        }

        return (CreateServicesFor(user), user);
    }

    /// <summary>
    /// The same, for a test that has no use for the user: <c>await using var services = await database.SignInNewUserAsync(token);</c>
    /// </summary>
    public async Task<ServiceProvider> SignInNewUserAsync(CancellationToken token) => (await CreateServicesForNewUserAsync(token)).Services;

    /// <summary>
    /// Builds the services with an existing user signed in: read only when asked.
    /// </summary>
    public ServiceProvider CreateServicesFor(User user, bool isReadOnly = false) =>
        new ServiceCollection()
            .AddLogging()
            .AddAllotmentServices(ConnectionString)
            .AddScoped<AuthenticationStateProvider>(_ => new SignedInUser(user, isReadOnly))
            .BuildServiceProvider();

    public async ValueTask InitializeAsync()
    {
        await ExecuteAsync($"{_server};Database=master", $"CREATE DATABASE [{_databaseName}]");

        var scripts = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "sql"), "*.sql").Order(StringComparer.Ordinal);

        foreach (var script in scripts)
        {
            await ExecuteAsync(ConnectionString, await File.ReadAllTextAsync(script));
        }
    }

    public async ValueTask DisposeAsync()
    {
        SqlConnection.ClearAllPools();

        await ExecuteAsync(
            $"{_server};Database=master",
            $"ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_databaseName}]");
    }

    public async Task<T?> ScalarAsync<T>(string sql)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);

        return (T?)await command.ExecuteScalarAsync();
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}