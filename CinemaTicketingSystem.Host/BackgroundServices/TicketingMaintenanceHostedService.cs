#region

using CinemaTicketingSystem.Application.Contracts.Ticketing;

#endregion

namespace CinemaTicketingSystem.WebApi.Host.BackgroundServices;

/// <summary>
///     Runs the time-driven rules of Ticketing: confirmed reservations expire when their time is up and expired seat
///     holds are deleted. Interval: "Ticketing:MaintenanceIntervalSeconds" (default 60).
/// </summary>
public sealed class TicketingMaintenanceHostedService(
    IServiceScopeFactory serviceScopeFactory,
    IConfiguration configuration,
    ILogger<TicketingMaintenanceHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        TimeSpan interval =
            TimeSpan.FromSeconds(Math.Max(1, configuration.GetValue("Ticketing:MaintenanceIntervalSeconds", 60)));

        using PeriodicTimer timer = new(interval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                try
                {
                    await using AsyncServiceScope scope = serviceScopeFactory.CreateAsyncScope();
                    TicketingMaintenanceResult result = await scope.ServiceProvider
                        .GetRequiredService<ITicketingMaintenanceAppService>()
                        .ExpireOverdueAsync(stoppingToken);

                    if (result.ExpiredReservations > 0 || result.DeletedSeatHolds > 0 ||
                        result.CancelledTicketIssuances > 0)
                        logger.LogInformation(
                            "[Maintenance] {ExpiredReservations} reservation(s) expired, {DeletedSeatHolds} expired seat hold(s) deleted, {CancelledTicketIssuances} unpaid ticket issuance(s) cancelled",
                            result.ExpiredReservations, result.DeletedSeatHolds, result.CancelledTicketIssuances);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "[Maintenance] Ticketing maintenance failed; it runs again in {Interval}",
                        interval);
                }
        }
        catch (OperationCanceledException)
        {
            // Host is shutting down.
        }
    }
}
