using FunEvents.Core.UseCases;

namespace FunEvents.Api.Jobs;

/// <summary>Every few seconds, releases the seats of holds that were not paid in time.</summary>
public sealed class ExpireHoldsJob(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<ExpireHoldsJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = configuration.GetValue("Reservations:ExpiryCheckInterval", TimeSpan.FromSeconds(30));
        using var timer = new PeriodicTimer(interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var expireHolds = scope.ServiceProvider.GetRequiredService<ExpireHolds>();

                var released = await expireHolds.ExecuteAsync(stoppingToken);
                if (released > 0)
                {
                    logger.LogInformation("Released {Count} expired hold(s)", released);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Never stop the job: try again on the next tick.
                logger.LogError(ex, "Expiring holds failed");
            }
        }
    }
}
