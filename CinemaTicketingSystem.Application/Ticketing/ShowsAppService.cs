#region

using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing;

/// <summary>Ticketing's "now showing" read model, answered from its own copies of the shows and movies.</summary>
public class ShowsAppService(
    IGenericRepository<ScheduledMovieShow> scheduledMovieShowRepository,
    IGenericRepository<ShowMovie> showMovieRepository) : IScopedDependency, IShowsAppService
{
    public async Task<AppResult<List<ShowSummaryDto>>> GetBookableShows()
    {
        Dictionary<Guid, string> titles = (await showMovieRepository.GetAllAsync())
            .ToDictionary(movie => movie.Id, movie => movie.Title);

        List<ShowSummaryDto> shows = [];
        foreach (ScheduledMovieShow show in await scheduledMovieShowRepository.GetAllAsync())
        {
            DateOnly? firstBookableDate = FirstBookableDate(show);
            if (firstBookableDate is null) continue;

            shows.Add(new ShowSummaryDto(show.Id, show.MovieId, titles.GetValueOrDefault(show.MovieId),
                show.StartTime, show.EndTime, new PriceDto(show.TicketPrice.Amount, show.TicketPrice.Currency),
                show.HallSeatCount, firstBookableDate.Value, show.LastScreeningDate));
        }

        return AppResult<List<ShowSummaryDto>>.SuccessAsOk(
            [.. shows.OrderBy(show => show.MovieTitle).ThenBy(show => show.StartTime)]);
    }

    /// <summary>The first screening day the show accepts bookings for, or null when none is left.</summary>
    private static DateOnly? FirstBookableDate(ScheduledMovieShow show)
    {
        DateOnly day = show.FirstScreeningDate > DomainClock.Today ? show.FirstScreeningDate : DomainClock.Today;
        if (!show.EnsureCanBeBooked(day).IsSuccess) day = day.AddDays(1);

        return day <= show.LastScreeningDate && show.EnsureCanBeBooked(day).IsSuccess ? day : null;
    }
}
