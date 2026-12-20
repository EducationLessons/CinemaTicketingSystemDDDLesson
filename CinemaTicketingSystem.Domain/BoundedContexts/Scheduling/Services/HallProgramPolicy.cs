using System.Globalization;
#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.Services;

/// <summary>
///     Owns the rules of a hall's programme that no single <see cref="Schedule" /> can check by itself: a movie
///     is not screened before its release, and two shows of one hall never overlap.
/// </summary>
public class HallProgramPolicy : IDomainService
{
    public DomainResult EnsureCanBeScheduled(
        MovieSnapshot movie,
        IReadOnlyCollection<Schedule> schedulesOfHall,
        ShowTime showTime,
        ScreeningPeriod screeningPeriod)
    {
        if (!movie.CanBeScreenedFrom(screeningPeriod.FirstScreeningDate))
            return DomainResult.Failure(ErrorCodes.MovieNotReleasedYet,
                movie.EarliestScreeningDate!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        // Two shows collide only when they play on a common day and their times (cleaning included) overlap.
        List<Schedule> conflicts = [.. schedulesOfHall
            .Where(schedule => schedule.ScreeningPeriod.Overlaps(screeningPeriod) &&
                               schedule.ShowTime.ConflictsWith(showTime))];

        return conflicts.Count == 0
            ? DomainResult.Success()
            : DomainResult.Failure(ErrorCodes.ShowTimeConflict,
                string.Join(", ", conflicts.Select(schedule => schedule.ShowTime.GetDisplayInfo())));
    }
}
