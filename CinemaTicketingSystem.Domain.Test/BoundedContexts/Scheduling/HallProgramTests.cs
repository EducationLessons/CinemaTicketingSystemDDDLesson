#region

using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.Services;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.Test.BoundedContexts.Scheduling;

public class HallProgramTests
{
    private static readonly Guid HallId = Guid.NewGuid();
    private static readonly ScreeningPeriod January = new(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31));
    private static readonly ScreeningPeriod March = new(new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31));
    private readonly MovieSnapshot _movie = new(Guid.NewGuid(), new Duration(90), ScreeningTechnology.Standard);
    private readonly HallProgramPolicy _policy = new();

    private static ShowTime At(int hour, int minute = 0, int durationMinutes = 90)
    {
        return ShowTime.Create(new TimeOnly(hour, minute), new Duration(durationMinutes));
    }

    private static Schedule Scheduled(ShowTime showTime, ScreeningPeriod period)
    {
        return new Schedule(Guid.NewGuid(), new CinemaHallSnapshot(HallId, 100, ScreeningTechnology.Standard),
            showTime, new Price(100, "TRY"), period);
    }

    [Fact]
    public void ShowThatEndsAfterMidnight_ConflictsWithAShowRightAfterMidnight()
    {
        ShowTime lateShow = At(23, 30); // ends 01:00 next day

        Assert.True(lateShow.ConflictsWith(At(0, 30)));
        Assert.True(At(0, 30).ConflictsWith(lateShow));
        Assert.False(lateShow.ConflictsWith(At(10)));
    }

    [Fact]
    public void CleaningTimeThatRunsPastMidnight_StillBlocksTheHall()
    {
        ShowTime eveningShow = At(22, 0, 110); // ends 23:50, cleaning until 00:20

        Assert.True(eveningShow.ConflictsWith(At(0, 0)));
    }

    [Fact]
    public void SameTime_ConflictsOnlyWhenTheScreeningDaysOverlap()
    {
        Schedule[] hallProgram = [Scheduled(At(19), January)];

        Assert.Equal(ErrorCodes.ShowTimeConflict,
            _policy.EnsureCanBeScheduled(_movie, hallProgram, At(19, 30), January).Error);
        Assert.True(_policy.EnsureCanBeScheduled(_movie, hallProgram, At(19, 30), March).IsSuccess);
    }

    [Fact]
    public void Movie_CannotBeScheduledBeforeItsReleaseDate()
    {
        MovieSnapshot unreleased = new(Guid.NewGuid(), new Duration(90), ScreeningTechnology.Standard,
            new DateOnly(2027, 2, 1));

        Assert.Equal(ErrorCodes.MovieNotReleasedYet,
            _policy.EnsureCanBeScheduled(unreleased, [], At(19), January).Error);
        Assert.True(_policy.EnsureCanBeScheduled(unreleased, [], At(19), March).IsSuccess);
    }

    [Fact]
    public void ScreeningPeriod_RejectsALastDayBeforeTheFirst()
    {
        Assert.Throws<ArgumentException>(() => new ScreeningPeriod(new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 9)));
    }
}
