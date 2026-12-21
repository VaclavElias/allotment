using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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
        services.AddScoped<AccountService>();
        services.AddScoped<ChangeNotifier>();
        services.AddScoped<CurrentUser>();
        services.AddScoped<DemoService>();
        services.AddScoped<PlotService>();
        services.AddScoped<PoolService>();
        services.AddScoped<UserService>();
        services.AddScoped<UserSettingsService>();

        return services;
    }
}