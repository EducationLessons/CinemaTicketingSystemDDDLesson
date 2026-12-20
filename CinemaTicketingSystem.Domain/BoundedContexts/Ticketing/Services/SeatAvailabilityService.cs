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
///     sold (paid issuance), being bought (issuance waiting for payment), reserved (confirmed reservation) or
///     held by somebody else (unexpired hold). Seat holds, reservations and ticket issuances are separate
///     aggregates, so the rule lives here.
/// </summary>
public class SeatAvailabilityService : IDomainService
{
    /// <summary>Checks that <paramref name="customerId" /> may take every seat in <paramref name="requestedSeats" />.</summary>
    /// <param name="customerId">Customer asking for the seats.</param>
    /// <param name="requestedSeats">Seats the customer wants.</param>
    /// <param name="seatHoldsOfScreening">Every active hold of the screening.</param>
    /// <param name="issuancesOfScreening">Every issuance of the screening that was not cancelled.</param>
    /// <param name="confirmedReservationsOfScreening">Every confirmed reservation of the screening.</param>
    public DomainResult EnsureSeatsAreFree(
        CustomerId customerId,
        IReadOnlyCollection<SeatPosition> requestedSeats,
        IReadOnlyCollection<SeatHold> seatHoldsOfScreening,
        IReadOnlyCollection<TicketIssuance> issuancesOfScreening,
        IReadOnlyCollection<Reservation> confirmedReservationsOfScreening)
    {
        foreach (SeatPosition seat in requestedSeats)
        {
            if (issuancesOfScreening.Any(issuance => issuance.IsConfirmed() && issuance.HasTicketForSeat(seat)))
                return DomainResult.Failure(ErrorCodes.DuplicateSeat, seat.Row, seat.Number);

            // An order that waits for payment blocks the seat for everybody, its own customer included:
            // nobody gets two orders for one seat.
            if (issuancesOfScreening.Any(issuance => issuance.IsAwaitingPayment() && issuance.HasTicketForSeat(seat)))
                return DomainResult.Failure(ErrorCodes.SeatAwaitingPayment, seat.Row, seat.Number);

            if (confirmedReservationsOfScreening.Any(reservation =>
                    reservation.CustomerId != customerId && reservation.HasSeat(seat)))
                return DomainResult.Failure(ErrorCodes.SeatAlreadyReserved, seat.Row, seat.Number);

            if (seatHoldsOfScreening.Any(hold =>
                    !hold.IsOwnedBy(customerId) && !hold.IsExpired() && hold.SeatPosition == seat))
                return DomainResult.Failure(ErrorCodes.SeatAlreadyHeld, seat.Row, seat.Number);
        }

        return DomainResult.Success();
    }

    /// <summary>
    ///     The seats nobody else can take right now, as a customer sees them before choosing: sold, being bought,
    ///     reserved or held. The same rule as <see cref="EnsureSeatsAreFree" />, without a customer of its own.
    /// </summary>
    public IReadOnlySet<SeatPosition> FindTakenSeats(
        IReadOnlyCollection<SeatHold> seatHoldsOfScreening,
        IReadOnlyCollection<TicketIssuance> issuancesOfScreening,
        IReadOnlyCollection<Reservation> confirmedReservationsOfScreening)
    {
        return issuancesOfScreening
            .Where(issuance => issuance.IsConfirmed() || issuance.IsAwaitingPayment())
            .SelectMany(issuance => issuance.TicketList.Select(ticket => ticket.SeatPosition))
            .Concat(confirmedReservationsOfScreening.SelectMany(reservation =>
                reservation.ReservationSeatList.Select(seat => seat.SeatPosition)))
            .Concat(seatHoldsOfScreening.Where(hold => !hold.IsExpired()).Select(hold => hold.SeatPosition))
            .ToHashSet();
    }

    /// <summary>Seats of the hall that are neither sold, nor being bought, nor reserved.</summary>
    public int CountAvailableSeats(
        int hallSeatCount,
        IReadOnlyCollection<TicketIssuance> issuancesOfScreening,
        IReadOnlyCollection<Reservation> confirmedReservationsOfScreening)
    {
        int takenSeatCount = issuancesOfScreening
            .Where(issuance => issuance.IsConfirmed() || issuance.IsAwaitingPayment())
            .SelectMany(issuance => issuance.TicketList.Select(ticket => ticket.SeatPosition))
            .Concat(confirmedReservationsOfScreening.SelectMany(reservation =>
                reservation.ReservationSeatList.Select(seat => seat.SeatPosition)))
            .Distinct()
            .Count();

        return Math.Max(0, hallSeatCount - takenSeatCount);
    }
}
