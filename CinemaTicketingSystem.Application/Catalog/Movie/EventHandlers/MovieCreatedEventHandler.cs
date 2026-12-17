#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.DomainEvents;

#endregion

namespace CinemaTicketingSystem.Application.Catalog.Movie.EventHandlers;

/// <summary>Tells the other bounded contexts that a movie exists (Scheduling keeps a snapshot of it).</summary>
public class MovieCreatedEventHandler(IIntegrationEventOutbox outbox) : IDomainEventHandler<MovieCreatedEvent>
{
    public Task HandleAsync(MovieCreatedEvent message, CancellationToken cancellationToken = default)
    {
        outbox.Enqueue(new MovieCreatedIntegrationEvent(message.MovieId, message.Duration.Minutes,
            (int)message.Technology));

        return Task.CompletedTask;
    }
}
