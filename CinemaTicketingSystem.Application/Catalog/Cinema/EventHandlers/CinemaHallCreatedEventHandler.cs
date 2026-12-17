#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.DomainEvents;

#endregion

namespace CinemaTicketingSystem.Application.Catalog.Cinema.EventHandlers;

/// <summary>Tells the other bounded contexts that a hall exists (Scheduling keeps a snapshot of it).</summary>
public class CinemaHallCreatedEventHandler(IIntegrationEventOutbox outbox) : IDomainEventHandler<CinemaHallCreatedEvent>
{
    public Task HandleAsync(CinemaHallCreatedEvent message, CancellationToken cancellationToken = default)
    {
        outbox.Enqueue(new CinemaHallCreatedIntegrationEvent(message.HallId, (int)message.hallTechnology,
            message.SeatCount, message.Seats.Codes.ToArray()));

        return Task.CompletedTask;
    }
}
