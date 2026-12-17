#region

using System.Text.Json;
using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.SharedKernel;
using Microsoft.Extensions.Logging;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Outbox;

public class IntegrationEventOutbox(AppDbContext context, ILogger<IntegrationEventOutbox> logger)
    : IIntegrationEventOutbox
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public void Enqueue(IIntegrationEvent integrationEvent)
    {
        Type eventType = integrationEvent.GetType();
        string payload = JsonSerializer.Serialize(integrationEvent, eventType, SerializerOptions);

        // Only added to the change tracker here; it is written by the SaveChanges that is already running,
        // in the same transaction as the aggregate that raised the event.
        OutboxMessage message = new(eventType.Name, payload, DomainClock.UtcNow);
        context.OutboxMessages.Add(message);

        logger.LogInformation("[IntegrationEvent] {EventName} stored in outbox ({OutboxId}): {Payload}",
            message.EventName, message.Id, payload);
    }
}
