using CompanyConnect.Application.Events;

namespace CompanyConnect.Api;

// Looks for events that start soon every 5 minutes, as long as the API is running.
public sealed class EventReminderWorker(IServiceScopeFactory scopes, ILogger<EventReminderWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var sent = await scope.ServiceProvider.GetRequiredService<IEventService>()
                    .SendRemindersAsync(stoppingToken);
                if (sent > 0)
                    logger.LogInformation("Sent {Count} event reminders.", sent);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not send the event reminders. Is the database up to date?");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
