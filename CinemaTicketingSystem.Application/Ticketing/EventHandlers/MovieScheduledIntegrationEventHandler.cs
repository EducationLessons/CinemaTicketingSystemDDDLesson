#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.EventHandlers;

public class MovieScheduledIntegrationEventHandler(
    IGenericRepository<ScheduledMovieShow> scheduledMovieShowRepository,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<MovieScheduledIntegrationEvent>
{
    public async Task HandleAsync(MovieScheduledIntegrationEvent message,
        CancellationToken cancellationToken = default)
    {
        // A redelivered message must not create the show twice.
        if (await scheduledMovieShowRepository.GetByIdAsync(message.ScheduleId, cancellationToken) is not null)
            return;

        ScheduledMovieShow show = new(message.ScheduleId, message.MovieId, message.HallId, message.StartTime,
            message.EndTime, new Price(message.TicketAmount, message.TicketCurrency),
            SeatLayout.FromCodes(message.HallSeats), message.FirstScreeningDate, message.LastScreeningDate);

        await scheduledMovieShowRepository.AddAsync(show, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
