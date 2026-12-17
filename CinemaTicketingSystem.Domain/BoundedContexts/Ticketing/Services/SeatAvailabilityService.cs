#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Services;

/// <summary>
///     Owns the rule "a seat of a screening belongs to at most one customer at a time". A seat is taken when it is
///     sold (confirmed ticket), reserved (confirmed reservation) or held by somebody else (unexpired hold).
///     Seat holds, reservations and ticket issuances are separate aggregates, so the rule lives here.
/// </summary>
public class SeatAvailabilityService : IDomainService
{
    /// <summary>Checks that <paramref name="customerId" /> may take every seat in <paramref name="requestedSeats" />.</summary>
    public DomainResult EnsureSeatsAreFree(
        CustomerId customerId,
        IReadOnlyCollection<SeatPosition> requestedSeats,
        IReadOnlyCollection<SeatHold> seatHoldsOfScreening,
        IReadOnlyCollection<TicketIssuance> confirmedIssuancesOfScreening,
        IReadOnlyCollection<Reservation> confirmedReservationsOfScreening)
    {
        foreach (SeatPosition seat in requestedSeats)
        {
            if (confirmedIssuancesOfScreening.Any(issuance => issuance.HasTicketForSeat(seat)))
                return DomainResult.Failure(ErrorCodes.DuplicateSeat, seat.Row, seat.Number);

            if (confirmedReservationsOfScreening.Any(reservation =>
                    reservation.CustomerId != customerId && reservation.HasSeat(seat)))
                return DomainResult.Failure(ErrorCodes.SeatAlreadyReserved, seat.Row, seat.Number);

            if (seatHoldsOfScreening.Any(hold =>
                    !hold.IsOwnedBy(customerId) && !hold.IsExpired() && hold.SeatPosition == seat))
                return DomainResult.Failure(ErrorCodes.SeatAlreadyHeld, seat.Row, seat.Number);
        }

        return DomainResult.Success();
    }

    /// <summary>Seats of the hall that are neither sold nor reserved.</summary>
    public int CountAvailableSeats(
        int hallSeatCount,
        IReadOnlyCollection<TicketIssuance> confirmedIssuancesOfScreening,
        IReadOnlyCollection<Reservation> confirmedReservationsOfScreening)
    {
        int takenSeatCount = confirmedIssuancesOfScreening
            .SelectMany(issuance => issuance.TicketList.Select(ticket => ticket.SeatPosition))
            .Concat(confirmedReservationsOfScreening.SelectMany(reservation =>
                reservation.ReservationSeatList.Select(seat => seat.SeatPosition)))
            .Distinct()
            .Count();

        return Math.Max(0, hallSeatCount - takenSeatCount);
    }
}
