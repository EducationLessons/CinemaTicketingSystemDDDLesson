#region

using System.Net;
using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Application.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing;

public class TicketIssuanceAppService(
    AppDependencyService appDependencyService,
    ITicketIssuanceRepository ticketIssuanceRepository,
    IReservationRepository reservationRepository,
    ScreeningSeatStateReader screeningSeatStateReader,
    SeatAvailabilityService seatAvailabilityService) : IScopedDependency, ITicketIssuanceAppService
{
    /// <summary>Issues tickets for the seats the customer holds and has confirmed.</summary>
    public async Task<AppResult<CreateTicketIssuanceResponse>> Create(CreateTicketIssuanceRequest request)
    {
        CustomerId customerId = appDependencyService.UserContext.UserId;

        ScheduledMovieShow? show = await screeningSeatStateReader.FindShowAsync(request.ScheduledMovieShowId);
        if (show is null)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(
                ErrorCodes.ScheduleNotFound, HttpStatusCode.NotFound);

        ScreeningSeatState state =
            await screeningSeatStateReader.LoadAsync(request.ScheduledMovieShowId, request.ScreeningDate);

        List<SeatHold> ownHolds = state.SeatHolds.Where(hold => hold.IsOwnedBy(customerId)).ToList();
        List<SeatPosition> seats = ownHolds.Where(hold => hold.CanBeConvertedToReservationOrPurchase())
            .Select(hold => hold.SeatPosition).ToList();

        if (seats.Count == 0)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(
                ownHolds.Any(hold => hold.IsExpired()) ? ErrorCodes.SeatHoldExpired : ErrorCodes.NoSeatHoldFound);

        DomainResult seatsAreFree = seatAvailabilityService.EnsureSeatsAreFree(customerId, seats, state.SeatHolds,
            state.ConfirmedIssuances, state.ConfirmedReservations);
        if (!seatsAreFree.IsSuccess)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(seatsAreFree.Error!,
                seatsAreFree.ErrorData, HttpStatusCode.Conflict);

        TicketIssuance ticketIssuance = new(request.ScheduledMovieShowId, customerId, request.ScreeningDate);
        foreach (SeatPosition seat in seats) ticketIssuance.AddTicket(seat, show.TicketPrice);

        await ticketIssuanceRepository.AddAsync(ticketIssuance);
        await appDependencyService.UnitOfWork.SaveChangesAsync();

        return AppResult<CreateTicketIssuanceResponse>.SuccessAsCreated(
            new CreateTicketIssuanceResponse(ticketIssuance.Id), string.Empty);
    }

    /// <summary>Issues tickets for the seats of a confirmed reservation.</summary>
    public async Task<AppResult<CreateTicketIssuanceResponse>> CreateFromReservation(Guid reservationId)
    {
        CustomerId customerId = appDependencyService.UserContext.UserId;

        Reservation? reservation = await reservationRepository.GetByIdAsync(reservationId);
        if (reservation is null || reservation.CustomerId != customerId)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(
                ErrorCodes.ReservationNotFound, HttpStatusCode.NotFound);

        if (!reservation.IsConfirmed())
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(
                ErrorCodes.ReservationNotConfirmed);

        if (reservation.IsExpired())
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(
                ErrorCodes.ReservationExpired);

        ScheduledMovieShow? show = await screeningSeatStateReader.FindShowAsync(reservation.ScheduledMovieShowId);
        if (show is null)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(
                ErrorCodes.ScheduleNotFound, HttpStatusCode.NotFound);

        ScreeningSeatState state = await screeningSeatStateReader.LoadAsync(reservation.ScheduledMovieShowId,
            reservation.ScreeningDate);

        List<SeatPosition> seats = reservation.ReservationSeatList.Select(seat => seat.SeatPosition).ToList();

        // The reservation itself is among the confirmed ones; it must not block its own seats.
        DomainResult seatsAreFree = seatAvailabilityService.EnsureSeatsAreFree(customerId, seats, state.SeatHolds,
            state.ConfirmedIssuances, state.ConfirmedReservations);
        if (!seatsAreFree.IsSuccess)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(seatsAreFree.Error!,
                seatsAreFree.ErrorData, HttpStatusCode.Conflict);

        TicketIssuance ticketIssuance = new(reservation.ScheduledMovieShowId, reservation.CustomerId,
            reservation.ScreeningDate, reservation.Id);
        foreach (SeatPosition seat in seats) ticketIssuance.AddTicket(seat, show.TicketPrice);

        await ticketIssuanceRepository.AddAsync(ticketIssuance);
        await appDependencyService.UnitOfWork.SaveChangesAsync();

        return AppResult<CreateTicketIssuanceResponse>.SuccessAsCreated(
            new CreateTicketIssuanceResponse(ticketIssuance.Id), string.Empty);
    }
}
