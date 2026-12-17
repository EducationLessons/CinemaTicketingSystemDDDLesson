#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.DomainEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.EventHandlers;

/// <summary>
///     Paid tickets keep their seats by themselves: in the same transaction as the confirmation the seat holds are
///     released and, when the tickets came from a reservation, the reservation is completed.
/// </summary>
public class TicketIssuanceConfirmedEventDomainEventHandler(
    ISeatHoldRepository seatHoldRepository,
    IReservationRepository reservationRepository)
    : IDomainEventHandler<TicketIssuanceConfirmedEvent>
{
    public async Task HandleAsync(TicketIssuanceConfirmedEvent message, CancellationToken cancellationToken = default)
    {
        await seatHoldRepository.DeleteByCustomerAndSeatsAsync(
            message.CustomerId,
            message.ScheduledMovieShowId,
            message.ScreeningDate,
            message.SeatPositions,
            cancellationToken);

        if (message.ReservationId is null) return;

        Reservation? reservation =
            await reservationRepository.GetByIdAsync(message.ReservationId.Value, cancellationToken);

        // An expired or cancelled reservation stays as it is; the paid tickets hold the seats anyway.
        if (reservation is not null && reservation.IsConfirmed()) reservation.Complete();
    }
}
