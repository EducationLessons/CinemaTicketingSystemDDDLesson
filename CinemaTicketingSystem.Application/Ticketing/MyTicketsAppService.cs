#region

using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.Specifications;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations.Specifications;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing;

/// <summary>The signed-in customer's tickets and reservations, from Ticketing's own data.</summary>
public class MyTicketsAppService(
    AppDependencyService appDependencyService,
    ITicketIssuanceRepository ticketIssuanceRepository,
    IReservationRepository reservationRepository,
    IGenericRepository<ScheduledMovieShow> scheduledMovieShowRepository,
    IGenericRepository<ShowMovie> showMovieRepository) : IScopedDependency, IMyTicketsAppService
{
    public async Task<AppResult<List<MyIssuanceDto>>> GetIssuances()
    {
        List<TicketIssuance> issuances = await ticketIssuanceRepository.ListAsync(
            new TicketIssuancesByCustomerSpec(appDependencyService.UserContext.UserId));
        ShowInfo shows = await LoadShowsAsync(issuances.Select(issuance => issuance.ScheduledMovieShowId));

        List<MyIssuanceDto> result =
        [
            .. issuances.Select(issuance => new MyIssuanceDto(issuance.Id, issuance.ScheduledMovieShowId,
                shows.TitleOf(issuance.ScheduledMovieShowId), issuance.ScreeningDate,
                shows.StartOf(issuance.ScheduledMovieShowId), StatusOf(issuance),
                new PriceDto(issuance.TotalPrice.Amount, issuance.TotalPrice.Currency), issuance.PaymentDueUtc,
                issuance.ReservationId,
                SortedSeats(issuance.TicketList.Select(ticket => ticket.SeatPosition))))
        ];

        return AppResult<List<MyIssuanceDto>>.SuccessAsOk(result);
    }

    public async Task<AppResult<List<MyReservationDto>>> GetReservations()
    {
        List<Reservation> reservations = await reservationRepository.ListAsync(
            new ReservationsByCustomerSpec(appDependencyService.UserContext.UserId));
        ShowInfo shows = await LoadShowsAsync(reservations.Select(reservation => reservation.ScheduledMovieShowId));

        List<MyReservationDto> result =
        [
            .. reservations.Select(reservation => new MyReservationDto(reservation.Id,
                reservation.ScheduledMovieShowId, shows.TitleOf(reservation.ScheduledMovieShowId),
                reservation.ScreeningDate, shows.StartOf(reservation.ScheduledMovieShowId), StatusOf(reservation),
                reservation.ExpirationTime, shows.PriceOf(reservation.ScheduledMovieShowId),
                SortedSeats(reservation.ReservationSeatList.Select(seat => seat.SeatPosition))))
        ];

        return AppResult<List<MyReservationDto>>.SuccessAsOk(result);
    }

    /// <summary>Seats in the order a customer reads them: row, then number.</summary>
    private static List<SeatPositionDto> SortedSeats(IEnumerable<SeatPosition> seats)
    {
        return
        [
            .. seats.OrderBy(seat => seat.Row, StringComparer.Ordinal).ThenBy(seat => seat.Number)
                .Select(seat => new SeatPositionDto(seat.Row, seat.Number))
        ];
    }

    private static string StatusOf(TicketIssuance issuance)
    {
        if (issuance.IsConfirmed()) return MyIssuanceStatus.Paid;
        if (issuance.Status == TicketIssuanceStatus.Cancelled) return MyIssuanceStatus.Cancelled;
        return issuance.IsPaymentOverdue() ? MyIssuanceStatus.PaymentOverdue : MyIssuanceStatus.AwaitingPayment;
    }

    /// <summary>A confirmed reservation whose time has passed is shown as expired before the job marks it.</summary>
    private static string StatusOf(Reservation reservation)
    {
        return reservation.Status == ReservationStatus.Confirmed && reservation.IsExpired()
            ? nameof(ReservationStatus.Expired)
            : reservation.Status.ToString();
    }

    private async Task<ShowInfo> LoadShowsAsync(IEnumerable<Guid> showIds)
    {
        Dictionary<Guid, ScheduledMovieShow> shows = [];
        foreach (Guid showId in showIds.Distinct())
            if (await scheduledMovieShowRepository.GetByIdAsync(showId) is { } show)
                shows[showId] = show;

        Dictionary<Guid, string> titles = [];
        foreach (Guid movieId in shows.Values.Select(show => show.MovieId).Distinct())
            if (await showMovieRepository.GetByIdAsync(movieId) is { } movie)
                titles[movieId] = movie.Title;

        return new ShowInfo(shows, titles);
    }

    private sealed record ShowInfo(Dictionary<Guid, ScheduledMovieShow> Shows, Dictionary<Guid, string> Titles)
    {
        public string? TitleOf(Guid showId)
        {
            return Shows.TryGetValue(showId, out ScheduledMovieShow? show)
                ? Titles.GetValueOrDefault(show.MovieId)
                : null;
        }

        public TimeOnly? StartOf(Guid showId)
        {
            return Shows.TryGetValue(showId, out ScheduledMovieShow? show) ? show.StartTime : null;
        }

        public PriceDto? PriceOf(Guid showId)
        {
            return Shows.TryGetValue(showId, out ScheduledMovieShow? show)
                ? new PriceDto(show.TicketPrice.Amount, show.TicketPrice.Currency)
                : null;
        }
    }
}
