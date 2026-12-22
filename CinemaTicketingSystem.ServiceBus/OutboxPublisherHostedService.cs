#region

using System.Text;
using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.Events;
using CinemaTicketingSystem.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

/// <summary>
///     Sends the integration events waiting in the outbox to RabbitMQ. A message is marked as published only after
///     the broker confirmed it, so a broker outage delays events instead of losing them (at-least-once delivery;
///     consumers are idempotent).
/// </summary>
public sealed class OutboxPublisherHostedService(
    IServiceScopeFactory serviceScopeFactory,
    IOutboxSignal outboxSignal,
    IEventFeed eventFeed,
    ILogger<OutboxPublisherHostedService> logger) : BackgroundService
{
    private const int BatchSize = 20;
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ErrorDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan delay = PollingInterval;

            try
            {
                if (await PublishPendingAsync(stoppingToken) == BatchSize) continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "[Outbox] Publishing failed; retrying in {Delay}", ErrorDelay);
                delay = ErrorDelay;
            }

            try
            {
                // Woken early when a unit of work committed new outbox rows.
                await outboxSignal.WaitAsync(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task<int> PublishPendingAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = serviceScopeFactory.CreateAsyncScope();
        IOutboxStore outboxStore = scope.ServiceProvider.GetRequiredService<IOutboxStore>();
        IIntegrationEventBus bus = scope.ServiceProvider.GetRequiredService<IIntegrationEventBus>();

        IReadOnlyList<OutboxEnvelope> pending = await outboxStore.GetPendingAsync(BatchSize, cancellationToken);

        foreach (OutboxEnvelope message in pending)
            try
            {
                logger.LogInformation("[IntegrationEvent] {EventName} publishing to RabbitMQ ({OutboxId})",
                    message.EventName, message.Id);

                await bus.PublishAsync(message.EventName, Encoding.UTF8.GetBytes(message.Payload),
                    message.Id.ToString(), cancellationToken);
                await outboxStore.MarkPublishedAsync(message.Id, cancellationToken);
                eventFeed.RecordIntegrationEvent(EventStage.Published, message.EventName, message.Payload, message.Id);

                logger.LogInformation("[IntegrationEvent] {EventName} confirmed by RabbitMQ, outbox row closed ({OutboxId})",
                    message.EventName, message.Id);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                await outboxStore.MarkFailedAsync(message.Id, exception.Message, cancellationToken);

                logger.LogWarning(exception,
                    "[IntegrationEvent] {EventName} could not be published ({OutboxId}, attempt {Attempt})",
                    message.EventName, message.Id, message.Attempts + 1);
            }

        return pending.Count;
    }
}
