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
    /// </summary>
    public static IServiceCollection AddAllotmentServices(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContextFactory<AllotmentDbContext>(options => options.UseSqlServer(connectionString));

        // The keys behind the sign-in cookie live in the database, so a restart signs nobody out.
        services.AddDataProtection()
            .SetApplicationName("Allotment")
            .PersistKeysToDbContext<AllotmentDbContext>();

        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<DemoOptions>();

        // The one client for an external system so far: a request that hangs gives up after half a minute.
        services.AddHttpClient<IExchangeRateSource, EcbExchangeRateSource>(client => client.Timeout = TimeSpan.FromSeconds(30));

        // The readers of statement files hold nothing, so one of each serves everybody.
        services.AddSingleton<IStatementReader, LloydsStatementReader>();
        services.AddSingleton<IStatementReader, LloydsCreditCardStatementReader>();
        services.AddSingleton<IStatementReader, SlovenskaSporitelnaStatementReader>();
        services.AddSingleton<StatementReaders>();

        services.AddScoped<AccountService>();
        services.AddScoped<AllotmentRuleService>();
        services.AddScoped<BankAccountService>();
        services.AddScoped<ChangeNotifier>();
        services.AddScoped<CurrentUser>();
        services.AddScoped<DemoService>();
        services.AddScoped<ExchangeRateUpdater>();
        services.AddScoped<PlannedLineService>();
        services.AddScoped<PlotService>();
        services.AddScoped<PoolService>();
        services.AddScoped<ProjectionService>();
        services.AddScoped<RateService>();
        services.AddScoped<RecordService>();
        services.AddScoped<RecordedService>();
        services.AddScoped<ComparisonService>();
        services.AddScoped<RecordRuleService>();
        services.AddScoped<StatementImportService>();
        services.AddScoped<UserService>();
        services.AddScoped<UserSettingsService>();

        return services;
    }
}