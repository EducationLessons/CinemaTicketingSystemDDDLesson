#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.DomainEvents;
using CinemaTicketingSystem.Domain.Repositories;

#endregion

namespace CinemaTicketingSystem.Application.Schedules.EventHandlers;

/// <summary>Tells Ticketing that a show can be sold, together with the seats of its hall.</summary>
public class MovieScheduledEventHandler(
    IGenericRepository<CinemaHallSnapshot> cinemaHallSnapshotRepository,
    IIntegrationEventOutbox outbox) : IDomainEventHandler<MovieScheduledEvent>
{
    public async Task HandleAsync(MovieScheduledEvent message, CancellationToken cancellationToken = default)
    {
        CinemaHallSnapshot? hall = await cinemaHallSnapshotRepository.GetByIdAsync(message.HallId, cancellationToken);

        outbox.Enqueue(new MovieScheduledIntegrationEvent(message.ScheduleId, message.MovieId, message.HallId,
            message.StartTime, message.EndTime, message.TicketAmount, message.TicketCurrency,
            hall?.Seats.Codes.ToArray() ?? [], message.FirstScreeningDate, message.LastScreeningDate));
    }
}
