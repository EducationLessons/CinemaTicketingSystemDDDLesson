#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Purchases.DomainEvents;

#endregion

namespace CinemaTicketingSystem.Application.Purchase.EventHandlers;

/// <summary>Tells Ticketing that the tickets of an issuance were paid.</summary>
public class PurchaseCreatedEventHandler(IIntegrationEventOutbox outbox) : IDomainEventHandler<PurchaseCreatedEvent>
{
    public Task HandleAsync(PurchaseCreatedEvent message, CancellationToken cancellationToken = default)
    {
        outbox.Enqueue(new PurchaseCreatedIntegrationEvent(message.PurchaseId, message.PayerId,
            message.TicketIssuanceId));

        return Task.CompletedTask;
    }
}
