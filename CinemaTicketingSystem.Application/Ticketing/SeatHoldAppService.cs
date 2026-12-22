#region

using System.Net;
using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Application.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds.Specifications;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.Exceptions;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing;

public class SeatHoldAppService(
    AppDependencyService appDependencyService,
    ISeatHoldRepository seatHoldRepository,
    ScreeningSeatStateReader screeningSeatStateReader,
    SeatAvailabilityService seatAvailabilityService)
    : IScopedDependency, ISeatHoldAppService
{
    public async Task<AppResult> CreateAsync(CreateSeatHoldRequest request)
    {




        CustomerId customerId = appDependencyService.UserContext.UserId;

        ScheduledMovieShow show = await screeningSeatStateReader.FindShowAsync(request.ScheduledMovieShowId) ?? throw UserFriendlyException.Create(ErrorCodes.ScheduleNotFound, HttpStatusCode.NotFound);
        List<SeatPosition> requestedSeats = [.. request.SeatPositions
            .Select(seat => new SeatPosition(seat.Row, seat.Number))
            .Distinct()];

        DomainResult canBeBooked = show.EnsureCanBeBooked(request.ScreeningDate);
        if (!canBeBooked.IsSuccess)
            return appDependencyService.LocalizeError.Error(canBeBooked.Error!, canBeBooked.ErrorData);

        DomainResult seatsExist = show.EnsureSeatsExist(requestedSeats);
        if (!seatsExist.IsSuccess)
            return appDependencyService.LocalizeError.Error(seatsExist.Error!, seatsExist.ErrorData);

        ScreeningSeatState state =
            await screeningSeatStateReader.LoadAsync(request.ScheduledMovieShowId, request.ScreeningDate);

        DomainResult seatsAreFree = seatAvailabilityService.EnsureSeatsAreFree(customerId, requestedSeats,
            state.SeatHolds, state.Issuances, state.ConfirmedReservations);

        if (!seatsAreFree.IsSuccess)
            return appDependencyService.LocalizeError.Error(seatsAreFree.Error!, seatsAreFree.ErrorData,
                HttpStatusCode.Conflict);

        // Expired holds on the requested seats are leftovers; they are removed so the seat can be held again.
        List<SeatHold> expiredHolds = [.. state.SeatHolds.Where(hold => hold.IsExpired() && requestedSeats.Contains(hold.SeatPosition))];
        await seatHoldRepository.DeleteRangeAsync(expiredHolds);

        // Idempotent: a seat this customer already holds is not held twice.
        List<SeatPosition> newSeats = [.. requestedSeats
            .Where(seat => !state.SeatHolds.Any(hold =>
                hold.IsOwnedBy(customerId) && !hold.IsExpired() && hold.SeatPosition == seat))];

        foreach (SeatPosition seat in newSeats)
            await seatHoldRepository.AddAsync(new SeatHold(request.ScheduledMovieShowId, customerId, seat,
                request.ScreeningDate));

        try
        {
            await appDependencyService.UnitOfWork.SaveChangesAsync();
        }
        catch (UniqueConstraintViolationException)
        {
            // Another customer took one of the seats between the check above and the save;
            // the unique index on (show, date, seat) is the last line of defence.
            SeatPosition seat = newSeats.First();
            return appDependencyService.LocalizeError.Error(ErrorCodes.SeatAlreadyHeld, [seat.Row, seat.Number],
                HttpStatusCode.Conflict);
        }

        return AppResult.SuccessAsNoContent();
    }

    public async Task<AppResult> ConfirmAsync(ConfirmSeatHoldRequest request)
    {
        Guid customerId = appDependencyService.UserContext.UserId;

        List<SeatHold> seatHolds = await seatHoldRepository.ListAsync(
            new UserSeatHoldsByScheduleAndDateSpec(customerId, request.ScheduledMovieShowId, request.ScreeningDate));

        List<SeatHold> liveHolds = [.. seatHolds.Where(hold => !hold.IsExpired())];

        if (liveHolds.Count == 0)
            return appDependencyService.LocalizeError.Error(seatHolds.Count == 0
                ? ErrorCodes.NoSeatHoldFound
                : ErrorCodes.SeatHoldExpired);

        foreach (SeatHold seatHold in liveHolds)
        {
            seatHold.ConfirmHold();
            await seatHoldRepository.UpdateAsync(seatHold);
        }

        await appDependencyService.UnitOfWork.SaveChangesAsync();

        return AppResult.SuccessAsNoContent();
    }

    public async Task<AppResult<List<MySeatHoldDto>>> GetMineAsync(Guid scheduledMovieShowId,
        DateOnly screeningDate)
    {
        Guid customerId = appDependencyService.UserContext.UserId;

        List<SeatHold> seatHolds = await seatHoldRepository.ListAsync(
            new UserSeatHoldsByScheduleAndDateSpec(customerId, scheduledMovieShowId, screeningDate));

        DateTime now = DomainClock.UtcNow;
        List<MySeatHoldDto> live = [.. seatHolds
            .Where(hold => !hold.IsExpired())
            .OrderBy(hold => hold.SeatPosition.Row, StringComparer.Ordinal)
            .ThenBy(hold => hold.SeatPosition.Number)
            .Select(hold => new MySeatHoldDto(hold.SeatPosition.Row, hold.SeatPosition.Number,
                hold.Status.ToString(), (int)Math.Ceiling((hold.ExpiresAt!.Value - now).TotalSeconds)))];

        return AppResult<List<MySeatHoldDto>>.SuccessAsOk(live);
    }

    /// <summary>Cancels the customer's holds of one screening; holds of other screenings are kept.</summary>
    public async Task<AppResult> Cancel(CancelSeatHoldRequest request)
    {
        Guid customerId = appDependencyService.UserContext.UserId;

        List<SeatHold> seatHolds = await seatHoldRepository.ListAsync(
            new UserSeatHoldsByScheduleAndDateSpec(customerId, request.ScheduledMovieShowId, request.ScreeningDate));

        await seatHoldRepository.DeleteRangeAsync(seatHolds);
        await appDependencyService.UnitOfWork.SaveChangesAsync();
        return AppResult.SuccessAsNoContent();
    }
}
