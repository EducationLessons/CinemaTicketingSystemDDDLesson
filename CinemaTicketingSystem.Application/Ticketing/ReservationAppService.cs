#region

using System.Net;
using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Application.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing;

public class ReservationAppService(
    AppDependencyService appDependencyService,
    IReservationRepository reservationRepository,
    ScreeningSeatStateReader screeningSeatStateReader,
    SeatAvailabilityService seatAvailabilityService,
    ReservationEligibilityPolicy reservationEligibilityPolicy) : IScopedDependency, IReservationAppService
{
    public async Task<AppResult<CreateReservationResponse>> Create(CreateReservationRequest request)
    {
        CustomerId customerId = appDependencyService.UserContext.UserId;

        ScheduledMovieShow? show = await screeningSeatStateReader.FindShowAsync(request.ScheduledMovieShowId);
        if (show is null)
            return appDependencyService.LocalizeError.Error<CreateReservationResponse>(ErrorCodes.ScheduleNotFound,
                HttpStatusCode.NotFound);

        DomainResult canBeBooked = show.EnsureCanBeBooked(request.ScreeningDate);
        if (!canBeBooked.IsSuccess)
            return appDependencyService.LocalizeError.Error<CreateReservationResponse>(canBeBooked.Error!,
                canBeBooked.ErrorData);

        DomainResult notTooLate = reservationEligibilityPolicy.IsReservationTooLate(show.StartTime,
            request.ScreeningDate);
        if (!notTooLate.IsSuccess)
            return appDependencyService.LocalizeError.Error<CreateReservationResponse>(notTooLate.Error!,
                notTooLate.ErrorData);

        ScreeningSeatState state =
            await screeningSeatStateReader.LoadAsync(request.ScheduledMovieShowId, request.ScreeningDate);

        List<SeatHold> ownHolds = state.SeatHolds.Where(hold => hold.IsOwnedBy(customerId)).ToList();
        List<SeatPosition> seats = ownHolds.Where(hold => !hold.IsExpired())
            .Select(hold => hold.SeatPosition).ToList();

        if (seats.Count == 0)
            return appDependencyService.LocalizeError.Error<CreateReservationResponse>(ownHolds.Count == 0
                ? ErrorCodes.NoSeatHoldFound
                : ErrorCodes.SeatHoldExpired);

        DomainResult seatsAreFree = seatAvailabilityService.EnsureSeatsAreFree(customerId, seats, state.SeatHolds,
            state.Issuances, state.ConfirmedReservations);
        if (!seatsAreFree.IsSuccess)
            return appDependencyService.LocalizeError.Error<CreateReservationResponse>(seatsAreFree.Error!,
                seatsAreFree.ErrorData, HttpStatusCode.Conflict);

        Reservation reservation = new(request.ScheduledMovieShowId, customerId, request.ScreeningDate);
        foreach (SeatPosition seat in seats) reservation.AddSeat(new ReservationSeat(seat));

        await reservationRepository.AddAsync(reservation);
        await appDependencyService.UnitOfWork.SaveChangesAsync();

        return AppResult<CreateReservationResponse>.SuccessAsOk(new CreateReservationResponse(reservation.Id));
    }

    public async Task<AppResult> Confirm(Guid reservationId)
    {
        CustomerId customerId = appDependencyService.UserContext.UserId;

        Reservation? reservation = await reservationRepository.GetByIdAsync(reservationId);
        if (reservation is null || reservation.CustomerId != customerId)
            return appDependencyService.LocalizeError.Error(ErrorCodes.ReservationNotFound, HttpStatusCode.NotFound);

        // Idempotent: confirming twice is not an error.
        if (reservation.IsConfirmed()) return AppResult.SuccessAsNoContent();

        ScheduledMovieShow? show = await screeningSeatStateReader.FindShowAsync(reservation.ScheduledMovieShowId);
        if (show is null)
            return appDependencyService.LocalizeError.Error(ErrorCodes.ScheduleNotFound, HttpStatusCode.NotFound);

        DomainResult notTooLate = reservationEligibilityPolicy.IsReservationTooLate(show.StartTime,
            reservation.ScreeningDate);
        if (!notTooLate.IsSuccess)
            return appDependencyService.LocalizeError.Error(notTooLate.Error!, notTooLate.ErrorData);

        ScreeningSeatState state = await screeningSeatStateReader.LoadAsync(reservation.ScheduledMovieShowId,
            reservation.ScreeningDate);

        List<SeatPosition> seats = reservation.ReservationSeatList.Select(seat => seat.SeatPosition).ToList();

        int availableSeatCount = seatAvailabilityService.CountAvailableSeats(show.HallSeatCount,
            state.Issuances, state.ConfirmedReservations);

        if (availableSeatCount <= 0)
            return appDependencyService.LocalizeError.Error(ErrorCodes.SeatNotAvailable, HttpStatusCode.Conflict);

        if (seats.Count > availableSeatCount)
            return appDependencyService.LocalizeError.Error(ErrorCodes.NotEnoughSeatsAvailable,
                [availableSeatCount], HttpStatusCode.Conflict);

        // A seat of any other confirmed reservation is taken, the customer's own ones included.
        SeatPosition? alreadyReserved = seats.FirstOrDefault(seat => state.ConfirmedReservations.Any(other =>
            other.Id != reservation.Id && other.HasSeat(seat)));
        if (alreadyReserved is not null)
            return appDependencyService.LocalizeError.Error(ErrorCodes.SeatAlreadyReserved,
                [alreadyReserved.Row, alreadyReserved.Number], HttpStatusCode.Conflict);

        DomainResult seatsAreFree = seatAvailabilityService.EnsureSeatsAreFree(customerId, seats, state.SeatHolds,
            state.Issuances, state.ConfirmedReservations);
        if (!seatsAreFree.IsSuccess)
            return appDependencyService.LocalizeError.Error(seatsAreFree.Error!, seatsAreFree.ErrorData,
                HttpStatusCode.Conflict);

        List<SeatHold> ownHolds = state.SeatHolds.Where(hold => hold.IsOwnedBy(customerId)).ToList();
        DomainResult holdsAreValid = reservationEligibilityPolicy.ValidateOwnershipAndValidity(ownHolds, seats);
        if (!holdsAreValid.IsSuccess)
            return appDependencyService.LocalizeError.Error(holdsAreValid.Error!, holdsAreValid.ErrorData);

        reservation.Confirm(show.StartTime);

        await reservationRepository.UpdateAsync(reservation);
        await appDependencyService.UnitOfWork.SaveChangesAsync();

        return AppResult.SuccessAsNoContent();
    }
}
