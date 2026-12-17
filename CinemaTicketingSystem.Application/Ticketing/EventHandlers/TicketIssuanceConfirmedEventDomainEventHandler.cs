#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.DomainEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.EventHandlers;

/// <summary>
///     When the tickets of a reservation are paid, the reservation has done its job: it is completed in the same
///     transaction as the confirmation. (Seat holds were already released when the tickets were issued.)
/// </summary>
public class TicketIssuanceConfirmedEventDomainEventHandler(IReservationRepository reservationRepository)
    : IDomainEventHandler<TicketIssuanceConfirmedEvent>
{
    public async Task HandleAsync(TicketIssuanceConfirmedEvent message, CancellationToken cancellationToken = default)
    {
        if (message.ReservationId is null) return;

        Reservation? reservation =
            await reservationRepository.GetByIdAsync(message.ReservationId.Value, cancellationToken);

        // An expired or cancelled reservation stays as it is; the paid tickets hold the seats anyway.
        if (reservation is not null && reservation.IsConfirmed()) reservation.Complete();
    }
}
