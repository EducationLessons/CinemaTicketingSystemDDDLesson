#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations.DomainEvents;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.EventHandlers;

/// <summary>
///     A confirmed reservation keeps its seats by itself, so the holds that led to it are released in the same
///     transaction as the confirmation.
/// </summary>
public class ReservationConfirmedEventHandler(
    IReservationRepository reservationRepository,
    ISeatHoldRepository seatHoldRepository) : IDomainEventHandler<ReservationConfirmedEvent>
{
    public async Task HandleAsync(ReservationConfirmedEvent message, CancellationToken cancellationToken = default)
    {
        // The reservation is the one being saved right now, so this returns the tracked instance.
        Reservation? reservation = await reservationRepository.GetByIdAsync(message.ReservationId, cancellationToken);
        if (reservation is null) return;

        await seatHoldRepository.DeleteByCustomerAndSeatsAsync(
            reservation.CustomerId,
            reservation.ScheduledMovieShowId,
            reservation.ScreeningDate,
            reservation.ReservationSeatList.Select(seat => seat.SeatPosition).ToList(),
            cancellationToken);
    }
}
