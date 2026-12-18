#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Schedules.IntegrationEventHandlers;

public class MovieCreatedIntegrationEventHandler(
    IGenericRepository<MovieSnapshot> movieSnapshotRepository,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<MovieCreatedIntegrationEvent>
{
    public async Task HandleAsync(MovieCreatedIntegrationEvent message, CancellationToken cancellationToken = default)
    {
        // A redelivered message must not create the snapshot twice.
        if (await movieSnapshotRepository.GetByIdAsync(message.MovieId, cancellationToken) is not null) return;

        MovieSnapshot snapshot = new(message.MovieId, new Duration(message.DurationMinutes),
            (ScreeningTechnology)message.SupportedTechnology, message.EarliestScreeningDate);

        await movieSnapshotRepository.AddAsync(snapshot, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
