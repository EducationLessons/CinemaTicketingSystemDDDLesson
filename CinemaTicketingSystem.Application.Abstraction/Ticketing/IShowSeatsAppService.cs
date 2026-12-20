namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

public interface IShowSeatsAppService
{
    Task<AppResult<GetShowSeatsResponse>> GetSeats(Guid scheduledMovieShowId, DateOnly screeningDate);
}
