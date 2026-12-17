#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.DomainEvents;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.EventHandlers;

/// <summary>Sold seats no longer need a hold: the holds are released in the same transaction as the confirmation.</summary>
public class TicketIssuanceConfirmedEventDomainEventHandler(ISeatHoldRepository seatHoldRepository)
    : IDomainEventHandler<TicketIssuanceConfirmedEvent>
{
    public Task HandleAsync(TicketIssuanceConfirmedEvent message, CancellationToken cancellationToken = default)
    {
        return seatHoldRepository.DeleteByCustomerAndSeatsAsync(
            message.CustomerId,
            message.ScheduledMovieShowId,
            message.ScreeningDate,
            message.SeatPositions,
            cancellationToken);
    }
}
