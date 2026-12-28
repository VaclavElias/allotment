using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Allotment.Infrastructure.Rates;
using Allotment.Infrastructure.Statements;

namespace Allotment.Services;

/// <summary>
/// Registers Allotment's services with the dependency injection container.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds every Allotment service and the database context factory they use. The web project calls this once from <c>Program.cs</c>.
    /// The time zone is the one the app's day is in (<see cref="Today"/>), by its name, such as <c>Europe/London</c>;
    /// with none it is the server's own.
    /// </summary>
    public static IServiceCollection AddAllotmentServices(this IServiceCollection services, string connectionString, string? timeZone = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var zone = ZoneNamed(timeZone);

        services.AddDbContextFactory<AllotmentDbContext>(options => options.UseSqlServer(connectionString));

        // The keys behind the sign-in cookie live in the database, so a restart signs nobody out, and the app
        // needs its database to issue or read a cookie.
        services.AddDataProtection()
            .SetApplicationName("Allotment")
            .PersistKeysToDbContext<AllotmentDbContext>();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new Today(provider.GetRequiredService<TimeProvider>(), zone));
        services.AddOptions<DemoOptions>();

        // The one client for an external system so far: a request that hangs gives up after half a minute.
        services.AddHttpClient<IExchangeRateSource, EcbExchangeRateSource>(client => client.Timeout = TimeSpan.FromSeconds(30));

        // The readers of statement files hold nothing, so one of each serves everybody.
        services.AddSingleton<IStatementReader, LloydsStatementReader>();
        services.AddSingleton<IStatementReader, LloydsCreditCardStatementReader>();
        services.AddSingleton<IStatementReader, SlovenskaSporitelnaStatementReader>();
        services.AddSingleton<StatementReaders>();

        // One for the process: it tells the windows of one user of each other's changes.
        services.AddSingleton<ChangeRelay>();

        services.AddScoped<AccountService>();
        services.AddScoped<AllotmentRuleService>();
        services.AddScoped<BankAccountService>();
        services.AddScoped<ChangeNotifier>();
        services.AddScoped<CurrentUser>();
        services.AddScoped<DemoService>();
        services.AddScoped<ExchangeRateUpdater>();
        services.AddScoped<ExplainingService>();
        services.AddScoped<PlannedLineService>();
        services.AddScoped<PlotService>();
        services.AddScoped<PoolService>();
        services.AddScoped<ProjectionQueries>();
        services.AddScoped<RateService>();
        services.AddScoped<RecordQueries>();
        services.AddScoped<RecordService>();
        services.AddScoped<RecordedQueries>();
        services.AddScoped<ComparisonQueries>();
        services.AddScoped<RecordRuleService>();
        services.AddScoped<StatementImportService>();
        services.AddScoped<UserService>();
        services.AddScoped<UserSettingsService>();

        return services;
    }

    // A name the server does not know stops the app as it starts, and not at the first midnight.
    private static TimeZoneInfo? ZoneNamed(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(name.Trim());
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new InvalidOperationException($"The time zone '{name}' is not one this server knows. Set 'App:TimeZone' to a name such as Europe/London, or leave it empty for the server's own zone.", exception);
        }
    }
}