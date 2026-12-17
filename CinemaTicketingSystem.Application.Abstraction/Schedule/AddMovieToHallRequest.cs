#region

using CinemaTicketingSystem.Application.Contracts.Ticketing;

#endregion

namespace CinemaTicketingSystem.Application.Contracts.Schedule;

/// <param name="EndTime">Optional; derived from the movie's duration when omitted.</param>
/// <param name="FirstScreeningDate">Optional; today, or the movie's release date when that is later.</param>
/// <param name="LastScreeningDate">Optional; 30 screening days when omitted.</param>
public record AddMovieToHallRequest(
    Guid MovieId,
    TimeOnly StartTime,
    TimeOnly? EndTime,
    PriceDto Price,
    DateOnly? FirstScreeningDate = null,
    DateOnly? LastScreeningDate = null);
