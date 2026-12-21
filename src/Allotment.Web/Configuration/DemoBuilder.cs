namespace Allotment.Web.Configuration;

/// <summary>
/// Builds the demo when the app starts, beside the start and not before it: a database that is away must not
/// keep the app from starting. Until it is done, and when it failed, there is no demo user to sign in as.
/// Registered only while <see cref="DemoOptions.Enabled"/> is true.
/// </summary>
public sealed class DemoBuilder(IServiceScopeFactory scopeFactory, ILogger<DemoBuilder> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The first await hands the start back to the host.
        await Task.Yield();

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            var wasBuilt = await scope.ServiceProvider.GetRequiredService<DemoService>().EnsureAsync(stoppingToken);

            logger.LogInformation("The demo is {Outcome}.", wasBuilt ? "built" : "already there");
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping: the next start builds it.
        }
        catch (Exception exception)
        {
            // The edge of a background task: whatever went wrong, the app runs on without its demo.
            logger.LogError(exception, "The demo could not be built, so nobody can sign in to it until the next start.");
        }
    }
}