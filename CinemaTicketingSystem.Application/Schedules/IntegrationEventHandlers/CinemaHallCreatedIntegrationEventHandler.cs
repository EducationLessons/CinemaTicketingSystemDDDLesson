#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Schedules.IntegrationEventHandlers;

public class CinemaHallCreatedIntegrationEventHandler(
    IGenericRepository<CinemaHallSnapshot> cinemaHallSnapshotRepository,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<CinemaHallCreatedIntegrationEvent>
{
    public async Task HandleAsync(CinemaHallCreatedIntegrationEvent message,
        CancellationToken cancellationToken = default)
    {
        // A redelivered message must not create the snapshot twice.
        if (await cinemaHallSnapshotRepository.GetByIdAsync(message.HallId, cancellationToken) is not null) return;

        CinemaHallSnapshot snapshot = new(message.HallId, message.SeatCount,
            (ScreeningTechnology)message.SupportedTechnologies, SeatLayout.FromCodes(message.Seats));

        await cinemaHallSnapshotRepository.AddAsync(snapshot, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
