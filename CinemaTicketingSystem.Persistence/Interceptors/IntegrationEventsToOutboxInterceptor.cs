#region

using System.Text.Json;
using CinemaTicketingSystem.Application.Contracts.Events;
using CinemaTicketingSystem.Infrastructure.Persistence.Outbox;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Interceptors;

/// <summary>
///     Moves the integration events of the tracked aggregates into the outbox right before the changes are written,
///     so an event is committed together with the change that raised it: it is never lost, and never published for
///     a change that was rolled back. OutboxPublisherHostedService (ServiceBus) sends the rows to the broker
///     afterwards.
///     Registered after <see cref="DomainEventsInterceptor" />: an aggregate changed by a domain event handler may
///     raise integration events too.
/// </summary>
internal class IntegrationEventsToOutboxInterceptor(IEventFeed? eventFeed = null) : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = new())
    {
        if (eventData.Context is not null) MoveIntegrationEventsToOutbox(eventData.Context);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (eventData.Context is not null) MoveIntegrationEventsToOutbox(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    private void MoveIntegrationEventsToOutbox(DbContext context)
    {
        List<IAggregateRoot> aggregates = [.. context.ChangeTracker
            .Entries<IAggregateRoot>()
            .Where(entry => entry.Entity.IntegrationEvents.Count > 0)
            .Select(entry => entry.Entity)];

        if (aggregates.Count == 0) return;

        // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
        ILogger logger = context.GetService<ILoggerFactory>()?.CreateLogger<IntegrationEventsToOutboxInterceptor>()
                         ?? NullLogger<IntegrationEventsToOutboxInterceptor>.Instance;

        foreach (IAggregateRoot aggregate in aggregates)
        {
            foreach (IIntegrationEvent integrationEvent in aggregate.IntegrationEvents)
            {
                Type eventType = integrationEvent.GetType();
                string payload = JsonSerializer.Serialize(integrationEvent, eventType, SerializerOptions);

                // The type name is the routing key in RabbitMQ.
                OutboxMessage message = new(eventType.Name, payload, DomainClock.UtcNow);
                context.Set<OutboxMessage>().Add(message);

                logger.LogInformation("[IntegrationEvent] {EventName} stored in outbox ({OutboxId}): {Payload}",
                    message.EventName, message.Id, payload);

                // The outbox id follows the event through the broker; the feed groups its stages by it.
                eventFeed?.RecordIntegrationEvent(EventStage.StoredInOutbox, message.EventName, payload, message.Id,
                    aggregate.GetType());
            }

            aggregate.ClearIntegrationEvents();
        }
    }
}
