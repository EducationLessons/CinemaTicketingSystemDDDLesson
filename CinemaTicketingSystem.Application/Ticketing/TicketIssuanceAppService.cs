#region

using System.Net;
using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.Contracts;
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
    ISeatHoldRepository seatHoldRepository,
    ScreeningSeatStateReader screeningSeatStateReader,
    SeatAvailabilityService seatAvailabilityService) : IScopedDependency, ITicketIssuanceAppService
{
    /// <summary>
    ///     Issues tickets for the seats the customer holds and has confirmed. From here on the issuance keeps the
    ///     seats (while it waits for payment, then for good), so the holds are released in the same transaction.
    /// </summary>
    public async Task<AppResult<CreateTicketIssuanceResponse>> Create(CreateTicketIssuanceRequest request)
    {
        CustomerId customerId = appDependencyService.UserContext.UserId;

        ScheduledMovieShow? show = await screeningSeatStateReader.FindShowAsync(request.ScheduledMovieShowId);
        if (show is null)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(
                ErrorCodes.ScheduleNotFound, HttpStatusCode.NotFound);

        DomainResult canBeBooked = show.EnsureCanBeBooked(request.ScreeningDate);
        if (!canBeBooked.IsSuccess)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(canBeBooked.Error!,
                canBeBooked.ErrorData);

        ScreeningSeatState state =
            await screeningSeatStateReader.LoadAsync(request.ScheduledMovieShowId, request.ScreeningDate);

        List<SeatHold> ownHolds = state.SeatHolds.Where(hold => hold.IsOwnedBy(customerId)).ToList();
        List<SeatHold> usableHolds = ownHolds.Where(hold => hold.CanBeConvertedToReservationOrPurchase()).ToList();
        List<SeatPosition> seats = usableHolds.Select(hold => hold.SeatPosition).ToList();

        if (seats.Count == 0)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(
                ownHolds.Any(hold => hold.IsExpired()) ? ErrorCodes.SeatHoldExpired : ErrorCodes.NoSeatHoldFound);

        DomainResult seatsAreFree = seatAvailabilityService.EnsureSeatsAreFree(customerId, seats, state.SeatHolds,
            state.Issuances, state.ConfirmedReservations);
        if (!seatsAreFree.IsSuccess)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(seatsAreFree.Error!,
                seatsAreFree.ErrorData, HttpStatusCode.Conflict);

        TicketIssuance ticketIssuance = new(request.ScheduledMovieShowId, customerId, request.ScreeningDate);
        foreach (SeatPosition seat in seats) ticketIssuance.AddTicket(seat, show.TicketPrice);

        CancelOverdueIssuancesOn(seats, state.Issuances);
        await ticketIssuanceRepository.AddAsync(ticketIssuance);
        await seatHoldRepository.DeleteRangeAsync(usableHolds);

        return await SaveAsync(ticketIssuance, seats);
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

        // The reservation itself is among the confirmed ones; it does not block its own seats. An order of the
        // same reservation that still waits for payment does: one reservation, one open order.
        DomainResult seatsAreFree = seatAvailabilityService.EnsureSeatsAreFree(customerId, seats, state.SeatHolds,
            state.Issuances, state.ConfirmedReservations);
        if (!seatsAreFree.IsSuccess)
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(seatsAreFree.Error!,
                seatsAreFree.ErrorData, HttpStatusCode.Conflict);

        TicketIssuance ticketIssuance = new(reservation.ScheduledMovieShowId, reservation.CustomerId,
            reservation.ScreeningDate, reservation.Id);
        foreach (SeatPosition seat in seats) ticketIssuance.AddTicket(seat, show.TicketPrice);

        CancelOverdueIssuancesOn(seats, state.Issuances);
        await ticketIssuanceRepository.AddAsync(ticketIssuance);

        return await SaveAsync(ticketIssuance, seats);
    }

    /// <summary>
    ///     An unpaid issuance whose payment time ran out no longer keeps its seats, but stays in the database until
    ///     the maintenance job cancels it. It is cancelled here, so it cannot collide with the new one.
    /// </summary>
    private static void CancelOverdueIssuancesOn(List<SeatPosition> seats, List<TicketIssuance> issuancesOfScreening)
    {
        foreach (TicketIssuance overdue in issuancesOfScreening.Where(issuance =>
                     issuance.IsPaymentOverdue() && seats.Any(issuance.HasTicketForSeat)))
            overdue.Cancel();
    }

    private async Task<AppResult<CreateTicketIssuanceResponse>> SaveAsync(TicketIssuance ticketIssuance,
        List<SeatPosition> seats)
    {
        try
        {
            await appDependencyService.UnitOfWork.SaveChangesAsync();
        }
        catch (Exception exception) when (exception is UniqueConstraintViolationException
                                              or ConcurrencyConflictException)
        {
            // Two orders for one seat were written at the same moment (also: the same request sent twice).
            // The database allows one seat of a screening in only one live (unpaid or paid) issuance, and a
            // seat hold can be released only once; this is the last line of defence.
            SeatPosition seat = seats.First();
            return appDependencyService.LocalizeError.Error<CreateTicketIssuanceResponse>(
                ErrorCodes.SeatAwaitingPayment, [seat.Row, seat.Number], HttpStatusCode.Conflict);
        }

        return AppResult<CreateTicketIssuanceResponse>.SuccessAsCreated(
            new CreateTicketIssuanceResponse(ticketIssuance.Id), string.Empty);
    }
}
