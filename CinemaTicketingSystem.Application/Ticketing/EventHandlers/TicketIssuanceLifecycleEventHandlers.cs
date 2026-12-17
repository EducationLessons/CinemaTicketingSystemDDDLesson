#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.DomainEvents;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.EventHandlers;

/// <summary>Tells Purchases what is waiting to be paid: the amount and the deadline.</summary>
public class TicketIssuanceCreatedEventHandler(
    ITicketIssuanceRepository ticketIssuanceRepository,
    IIntegrationEventOutbox outbox) : IDomainEventHandler<TicketIssuanceCreatedEvent>
{
    public async Task HandleAsync(TicketIssuanceCreatedEvent message, CancellationToken cancellationToken = default)
    {
        // The event is raised in the constructor, before the tickets are added. The issuance being saved right
        // now is the tracked instance, so the total is read from there.
        TicketIssuance? issuance =
            await ticketIssuanceRepository.GetByIdAsync(message.TicketIssuanceId, cancellationToken);
        if (issuance?.PaymentDueUtc is null) return;

        outbox.Enqueue(new TicketIssuanceCreatedIntegrationEvent(issuance.Id, issuance.CustomerId,
            issuance.TotalPrice.Amount, issuance.TotalPrice.Currency, issuance.PaymentDueUtc.Value));
    }
}

/// <summary>Tells Purchases that an issuance can no longer be paid.</summary>
public class TicketIssuanceCancelledEventHandler(IIntegrationEventOutbox outbox)
    : IDomainEventHandler<TicketIssuanceCancelledEvent>
{
    public Task HandleAsync(TicketIssuanceCancelledEvent message, CancellationToken cancellationToken = default)
    {
        outbox.Enqueue(new TicketIssuanceCancelledIntegrationEvent(message.TicketIssuanceId));
        return Task.CompletedTask;
    }
}
