#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.Repositories;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.EventHandlers;

/// <summary>
///     Customer-Supplier: Ticketing (customer) needs the new time of a show, Scheduling (supplier) publishes it.
///     Applying the same time twice changes nothing, so a redelivered message is harmless.
/// </summary>
public class MovieShowTimeChangedIntegrationEventHandler(
    IGenericRepository<ScheduledMovieShow> scheduledMovieShowRepository,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<MovieShowTimeChangedIntegrationEvent>
{
    public async Task HandleAsync(MovieShowTimeChangedIntegrationEvent message,
        CancellationToken cancellationToken = default)
    {
        // The two events travel on separate queues, so this one can overtake MovieScheduledIntegrationEvent.
        // Failing lets the bus deliver it again instead of losing the change.
        ScheduledMovieShow show =
            await scheduledMovieShowRepository.GetByIdAsync(message.ScheduleId, cancellationToken)
            ?? throw new InvalidOperationException(
                $"Show {message.ScheduleId} is not known to Ticketing yet; its time change cannot be applied.");

        show.ChangeShowTime(message.StartTime, message.EndTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
