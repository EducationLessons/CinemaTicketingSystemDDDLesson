namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

public interface IShowsAppService
{
    Task<AppResult<List<ShowSummaryDto>>> GetBookableShows();
}
