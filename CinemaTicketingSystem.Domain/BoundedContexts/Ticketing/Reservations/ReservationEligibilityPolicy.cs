#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;

public class ReservationEligibilityPolicy : IDomainService
{
    /// <summary>Every reserved seat must be backed by a confirmed, unexpired hold of the same customer.</summary>
    public DomainResult ValidateOwnershipAndValidity(
        IReadOnlyCollection<SeatHold> seatHolds,
        IReadOnlyCollection<SeatPosition> reservedSeats)
    {
        foreach (SeatPosition seat in reservedSeats)
        {
            SeatHold? seatHold = seatHolds.FirstOrDefault(hold => hold.SeatPosition == seat);

            if (seatHold is null)
                return DomainResult.Failure(ErrorCodes.SeatHoldNotFound);

            if (!seatHold.CanBeConvertedToReservationOrPurchase())
                return DomainResult.Failure(ErrorCodes.SeatHoldExpired);
        }

        return DomainResult.Success();
    }

    public DomainResult IsReservationTooLate(TimeOnly movieStartTime, DateOnly screeningDate)
    {
        DateTime showStartsAt = screeningDate.ToDateTime(movieStartTime);
        TimeSpan timeUntilShow = showStartsAt - DomainClock.UtcNow;

        return timeUntilShow < TimeSpan.FromHours(ReservationRules.BookingCutoffHours)
            ? DomainResult.Failure(ErrorCodes.ReservationTooLate, ReservationRules.BookingCutoffHours)
            : DomainResult.Success();
    }
}
