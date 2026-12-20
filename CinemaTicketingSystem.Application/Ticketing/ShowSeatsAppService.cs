#region

using System.Net;
using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Application.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing;

/// <summary>
///     Ticketing's read model: the seat map of one screening. It is answered from Ticketing's own data only
///     (the copies of the show and the movie, the holds, issuances and reservations); no other bounded context
///     is asked.
/// </summary>
public class ShowSeatsAppService(
    AppDependencyService appDependencyService,
    ScreeningSeatStateReader screeningSeatStateReader,
    SeatAvailabilityService seatAvailabilityService,
    IGenericRepository<ShowMovie> showMovieRepository) : IScopedDependency, IShowSeatsAppService
{
    public async Task<AppResult<GetShowSeatsResponse>> GetSeats(Guid scheduledMovieShowId, DateOnly screeningDate)
    {
        ScheduledMovieShow? show = await screeningSeatStateReader.FindShowAsync(scheduledMovieShowId);
        if (show is null)
            return appDependencyService.LocalizeError.Error<GetShowSeatsResponse>(ErrorCodes.ScheduleNotFound,
                HttpStatusCode.NotFound);

        DomainResult canBeBooked = show.EnsureCanBeBooked(screeningDate);
        if (!canBeBooked.IsSuccess)
            return appDependencyService.LocalizeError.Error<GetShowSeatsResponse>(canBeBooked.Error!,
                canBeBooked.ErrorData);

        ScreeningSeatState state = await screeningSeatStateReader.LoadAsync(scheduledMovieShowId, screeningDate);
        IReadOnlySet<SeatPosition> takenSeats = seatAvailabilityService.FindTakenSeats(state.SeatHolds,
            state.Issuances, state.ConfirmedReservations);

        List<ShowSeatDto> seats =
        [
            .. show.HallSeats.Seats.Select(seat => new ShowSeatDto(seat.Row, seat.Number, !takenSeats.Contains(seat)))
        ];

        ShowMovie? movie = await showMovieRepository.GetByIdAsync(show.MovieId);

        return AppResult<GetShowSeatsResponse>.SuccessAsOk(new GetShowSeatsResponse(show.Id, show.MovieId,
            movie?.Title, screeningDate, show.StartTime, show.EndTime,
            new PriceDto(show.TicketPrice.Amount, show.TicketPrice.Currency),
            seats.Count(seat => seat.IsAvailable), seats));
    }
}
