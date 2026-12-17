#region

using CinemaTicketingSystem.Domain.Repositories;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds.Specifications;

/// <summary>
///     Every seat hold of a screening, whatever its status or owner. The caller decides which ones still block a
///     seat (<see cref="SeatHold.IsExpired" />) and which ones are leftovers to clean up.
/// </summary>
public sealed class SeatHoldsByScheduleAndDateSpec : Specification<SeatHold>
{
    public SeatHoldsByScheduleAndDateSpec(Guid scheduledMovieShowId, DateOnly screeningDate)
    {
        AddCriteria(x =>
            x.ScheduledMovieShowId == scheduledMovieShowId &&
            x.ScreeningDate == screeningDate);
    }
}
