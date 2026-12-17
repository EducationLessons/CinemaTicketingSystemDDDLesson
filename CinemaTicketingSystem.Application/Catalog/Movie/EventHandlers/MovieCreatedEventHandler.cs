#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.DomainEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.Repositories;

#endregion

namespace CinemaTicketingSystem.Application.Catalog.Movie.EventHandlers;

/// <summary>Tells the other bounded contexts that a movie exists (Scheduling keeps a snapshot of it).</summary>
public class MovieCreatedEventHandler(IMovieRepository movieRepository, IIntegrationEventOutbox outbox)
    : IDomainEventHandler<MovieCreatedEvent>
{
    public async Task HandleAsync(MovieCreatedEvent message, CancellationToken cancellationToken = default)
    {
        // The event is raised in the constructor; the release date is set afterwards. The movie being saved
        // right now is the tracked instance, so it is read from there.
        Domain.BoundedContexts.Catalog.Movie? movie =
            await movieRepository.GetByIdAsync(message.MovieId, cancellationToken);

        DateOnly? earliestScreeningDate = movie?.EarliestShowingDate is { } date
            ? DateOnly.FromDateTime(date)
            : null;

        outbox.Enqueue(new MovieCreatedIntegrationEvent(message.MovieId, message.Duration.Minutes,
            (int)message.Technology, earliestScreeningDate));
    }
}
