#region

using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations.Specifications;

/// <summary>
///     Confirmed reservations of a screening that are still valid; their seats are taken. A reservation past its
///     expiration time does not count, even if the clean-up job has not marked it as expired yet.
/// </summary>
public sealed class ConfirmedReservationsByScheduleAndDateSpec : Specification<Reservation>
{
    public ConfirmedReservationsByScheduleAndDateSpec(Guid scheduledMovieShowId, DateOnly screeningDate)
    {
        DateTime utcNow = DomainClock.UtcNow;

        AddCriteria(x =>
            x.ScheduledMovieShowId == scheduledMovieShowId &&
            x.ScreeningDate == screeningDate &&
            x.Status == ReservationStatus.Confirmed &&
            x.ExpirationTime > utcNow);
    }
}

/// <summary>Confirmed reservations whose expiration time has passed; the clean-up job expires them.</summary>
public sealed class OverdueConfirmedReservationsSpec : Specification<Reservation>
{
    public OverdueConfirmedReservationsSpec(DateTime utcNow)
    {
        AddCriteria(x => x.Status == ReservationStatus.Confirmed && x.ExpirationTime <= utcNow);
    }
}
