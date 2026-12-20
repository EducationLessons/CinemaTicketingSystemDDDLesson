using CinemaTicketingSystem.Application.Contracts.Schedule;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Application.Test.core;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.IntegrationEvents;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Application.Test;

public class ScheduleAppServiceTests : BaseIntegrationTest
{
    private readonly Guid _hallId = Guid.NewGuid();
    private readonly Guid _movieId = Guid.NewGuid();
    private readonly IScheduleAppService _scheduleAppService;

    public ScheduleAppServiceTests(IntegrationTestWebAppFactory factory) : base(factory)
    {
        _scheduleAppService = GetService<IScheduleAppService>();
    }

    [Fact]
    public async Task UpdateShowTime_MovesTheShowAndPublishesTheChangeForTicketing()
    {
        Guid scheduleId = await ScheduleMovieAt(new TimeOnly(10, 0));

        var result = await _scheduleAppService.UpdateShowTime(scheduleId, new UpdateShowTimeRequest(new TimeOnly(14, 0)));

        Assert.True(result.IsSuccess);
        Schedule schedule = await DbContext.Schedules.AsNoTracking().SingleAsync(x => x.Id == scheduleId);
        Assert.Equal(new TimeOnly(14, 0), schedule.ShowTime.StartTime);
        Assert.Equal(new TimeOnly(16, 0), schedule.ShowTime.EndTime);
        Assert.Contains(await DbContext.OutboxMessages.AsNoTracking().ToListAsync(), message =>
            message.EventName.Contains(nameof(MovieShowTimeChangedIntegrationEvent)) &&
            message.Payload.Contains(scheduleId.ToString()));
    }

    [Fact]
    public async Task UpdateShowTime_OntoAnotherShowOfTheHall_IsRejectedAndKeepsTheOldTime()
    {
        Guid scheduleId = await ScheduleMovieAt(new TimeOnly(10, 0));
        await ScheduleMovieAt(new TimeOnly(14, 0));

        var result = await _scheduleAppService.UpdateShowTime(scheduleId, new UpdateShowTimeRequest(new TimeOnly(14, 30)));

        Assert.True(result.IsFail);
        Schedule schedule = await DbContext.Schedules.AsNoTracking().SingleAsync(x => x.Id == scheduleId);
        Assert.Equal(new TimeOnly(10, 0), schedule.ShowTime.StartTime);
    }

    [Fact]
    public async Task UpdateShowTime_WithUnknownSchedule_ReturnsError()
    {
        var result = await _scheduleAppService.UpdateShowTime(Guid.NewGuid(), new UpdateShowTimeRequest(new TimeOnly(14, 0)));

        Assert.True(result.IsFail);
    }

    /// <summary>Puts a 120 minute movie on this test's own hall and returns the id of the new schedule.</summary>
    private async Task<Guid> ScheduleMovieAt(TimeOnly startTime)
    {
        if (!await DbContext.MovieSchedules.AnyAsync(x => x.Id == _movieId))
        {
            DbContext.MovieSchedules.Add(new MovieSnapshot(_movieId, new Duration(120), ScreeningTechnology.Standard));
            DbContext.CinemaHallSchedules.Add(new CinemaHallSnapshot(_hallId, 100, ScreeningTechnology.Standard));
            await DbContext.SaveChangesAsync();
        }

        var added = await _scheduleAppService.AddMovieToHall(_hallId,
            new AddMovieToHallRequest(_movieId, startTime, null, new PriceDto(100m, "TRY")));
        Assert.True(added.IsSuccess);

        return (await DbContext.Schedules.AsNoTracking().Where(x => x.HallId == _hallId).ToListAsync())
            .Single(x => x.ShowTime.StartTime == startTime).Id;
    }
}
