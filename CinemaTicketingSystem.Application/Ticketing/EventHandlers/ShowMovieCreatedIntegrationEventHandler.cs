#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.Repositories;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.EventHandlers;

/// <summary>
///     Ticketing's subscription to Catalog's MovieCreatedIntegrationEvent. Scheduling consumes the same event for
///     its own snapshot; Ticketing takes only the title.
/// </summary>
public class ShowMovieCreatedIntegrationEventHandler(
    IGenericRepository<ShowMovie> showMovieRepository,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<MovieCreatedIntegrationEvent>
{
    public async Task HandleAsync(MovieCreatedIntegrationEvent message, CancellationToken cancellationToken = default)
    {
        // A redelivered message must not create the copy twice.
        if (await showMovieRepository.GetByIdAsync(message.MovieId, cancellationToken) is not null) return;

        await showMovieRepository.AddAsync(new ShowMovie(message.MovieId, message.Title), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
