namespace Allotment.Web.Configuration;

/// <summary>
/// Fetches the reference rates when the app starts and once a day after that, beside the start and not before
/// it. A fetch that fails is logged and the rates of the day before stand. Registered only while
/// <c>Rates:Enabled</c> is true. It works for no user, so the <c>CurrentUser</c> of its scope is told nothing.
/// </summary>
public sealed class RateFetcher(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<RateFetcher> logger) : BackgroundService
{
    private static readonly TimeSpan _pause = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The first await hands the start back to the host.
        await Task.Yield();

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await FetchAsync(stoppingToken);
                await Task.Delay(_pause, timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping: the next start fetches again.
        }
    }

    private async Task FetchAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            var stored = await scope.ServiceProvider.GetRequiredService<ExchangeRateUpdater>().UpdateAsync(stoppingToken);

            logger.LogInformation("The reference rates were fetched: {Stored} new.", stored);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // The edge of a background task: whatever went wrong, the app runs on with the rates it has.
            logger.LogWarning(exception, "The reference rates could not be fetched, so the rates of the day before stand until the next try.");
        }
    }
}