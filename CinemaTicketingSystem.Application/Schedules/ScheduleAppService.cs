#region

using System.Net;
using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Schedule;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.Repositories;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.Specifications;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.Exceptions;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Schedules;

public class ScheduleAppService(
    IGenericRepository<CinemaHallSnapshot> cinemaHallSnapshotRepository,
    IGenericRepository<MovieSnapshot> movieShotRepository,
    MovieHallCompatibilityService movieHallCompatibilityService,
    HallProgramPolicy hallProgramPolicy,
    IScheduleRepository scheduleRepository,
    AppDependencyService appDependencyService) : IScopedDependency, IScheduleAppService
{
    public async Task<AppResult> AddMovieToHall(Guid hallId, AddMovieToHallRequest request)
    {
        MovieSnapshot movie = await movieShotRepository.GetByIdAsync(request.MovieId) ?? throw UserFriendlyException.Create(ErrorCodes.MovieNotFound, HttpStatusCode.NotFound);
        CinemaHallSnapshot? hall = await cinemaHallSnapshotRepository.GetByIdAsync(hallId);
        if (hall is null) return appDependencyService.LocalizeError.Error(ErrorCodes.CinemaHallNotFound);

        DomainResult compatible = movieHallCompatibilityService.IsCompatible(movie, hall);
        if (!compatible.IsSuccess)
            return appDependencyService.LocalizeError.Error(compatible.Error!, compatible.ErrorData);

        ShowTime? showTime = ResolveShowTime(movie, request.StartTime, request.EndTime);
        if (showTime is null) return appDependencyService.LocalizeError.Error(ErrorCodes.MovieDurationMismatch);

        // Without dates in the request the show starts today (or on the movie's release date, when that is
        // later) and runs for the default number of days.
        DateOnly today = DomainClock.Today;
        DateOnly firstScreeningDate = request.FirstScreeningDate ??
                                      (movie.EarliestScreeningDate is { } release && release > today
                                          ? release
                                          : today);
        DateOnly lastScreeningDate = request.LastScreeningDate ??
                                     firstScreeningDate.AddDays(ScreeningPeriod.DefaultRunDays - 1);

        if (lastScreeningDate < firstScreeningDate)
            return appDependencyService.LocalizeError.Error(ErrorCodes.InvalidScreeningPeriod);

        ScreeningPeriod screeningPeriod = new(firstScreeningDate, lastScreeningDate);

        List<Schedule> schedulesOfHall = await scheduleRepository.ListAsync(new SchedulesByHallIdSpec(hallId));

        DomainResult canBeScheduled =
            hallProgramPolicy.EnsureCanBeScheduled(movie, schedulesOfHall, showTime, screeningPeriod);
        if (!canBeScheduled.IsSuccess)
            return appDependencyService.LocalizeError.Error(canBeScheduled.Error!, canBeScheduled.ErrorData,
                canBeScheduled.Error == ErrorCodes.ShowTimeConflict
                    ? HttpStatusCode.Conflict
                    : HttpStatusCode.BadRequest);

        Schedule schedule = new(request.MovieId, hall, showTime,
            new Price(request.Price.Amount, request.Price.Currency), screeningPeriod);

        await scheduleRepository.AddAsync(schedule);

        // Every change of a hall's programme bumps the hall's version. Two requests for the same hall at the
        // same moment both read the old version; only one of them can write the new one.
        hall.RegisterProgramChange();
        await cinemaHallSnapshotRepository.UpdateAsync(hall);

        try
        {
            await appDependencyService.UnitOfWork.SaveChangesAsync();
        }
        catch (ConcurrencyConflictException)
        {
            return appDependencyService.LocalizeError.Error(ErrorCodes.HallProgramChanged, HttpStatusCode.Conflict);
        }

        return AppResult.SuccessAsNoContent();
    }

    public async Task<AppResult> UpdateShowTime(Guid scheduleId, UpdateShowTimeRequest request)
    {
        Schedule? schedule = await scheduleRepository.GetByIdAsync(scheduleId);
        if (schedule is null)
            return appDependencyService.LocalizeError.Error(ErrorCodes.ScheduleNotFound, HttpStatusCode.NotFound);

        MovieSnapshot movie = await movieShotRepository.GetByIdAsync(schedule.MovieId) ??
                              throw UserFriendlyException.Create(ErrorCodes.MovieNotFound, HttpStatusCode.NotFound);
        CinemaHallSnapshot? hall = await cinemaHallSnapshotRepository.GetByIdAsync(schedule.HallId);
        if (hall is null) return appDependencyService.LocalizeError.Error(ErrorCodes.CinemaHallNotFound);

        ShowTime? showTime = ResolveShowTime(movie, request.StartTime, request.EndTime);
        if (showTime is null) return appDependencyService.LocalizeError.Error(ErrorCodes.MovieDurationMismatch);

        // The new time must fit between the other shows of the hall; the show itself is not its own conflict.
        List<Schedule> otherSchedulesOfHall =
        [
            .. (await scheduleRepository.ListAsync(new SchedulesByHallIdSpec(schedule.HallId)))
            .Where(other => other.Id != schedule.Id)
        ];

        DomainResult canBeScheduled =
            hallProgramPolicy.EnsureCanBeScheduled(movie, otherSchedulesOfHall, showTime, schedule.ScreeningPeriod);
        if (!canBeScheduled.IsSuccess)
            return appDependencyService.LocalizeError.Error(canBeScheduled.Error!, canBeScheduled.ErrorData,
                canBeScheduled.Error == ErrorCodes.ShowTimeConflict
                    ? HttpStatusCode.Conflict
                    : HttpStatusCode.BadRequest);

        // Publishes MovieShowTimeChangedIntegrationEvent: Ticketing moves its own copy of the show.
        schedule.UpdateShowTime(showTime);
        await scheduleRepository.UpdateAsync(schedule);

        hall.RegisterProgramChange();
        await cinemaHallSnapshotRepository.UpdateAsync(hall);

        try
        {
            await appDependencyService.UnitOfWork.SaveChangesAsync();
        }
        catch (ConcurrencyConflictException)
        {
            return appDependencyService.LocalizeError.Error(ErrorCodes.HallProgramChanged, HttpStatusCode.Conflict);
        }

        return AppResult.SuccessAsNoContent();
    }

    /// <summary>Null when the given end time does not match the movie's duration.</summary>
    private static ShowTime? ResolveShowTime(MovieSnapshot movie, TimeOnly startTime, TimeOnly? endTime)
    {
        if (!endTime.HasValue) return ShowTime.Create(startTime, movie.Duration);

        return movie.IsValidDuration(startTime, endTime.Value) ? ShowTime.Create(startTime, endTime.Value) : null;
    }

    public async Task<AppResult<List<GetMoviesByHallIdResponse>>> GetMoviesByHallId(Guid hallId)
    {
        List<Schedule> schedules = await scheduleRepository.ListAsync(new SchedulesByHallIdSpec(hallId));

        List<GetMoviesByHallIdResponse> response = [.. schedules.Select(x => new GetMoviesByHallIdResponse(x.Id, x.MovieId, x.ShowTime.StartTime, x.ShowTime.EndTime))];

        return AppResult<List<GetMoviesByHallIdResponse>>.SuccessAsOk(response);
    }
}
