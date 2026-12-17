namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

/// <summary>Names the screening whose seat holds are cancelled; holds of other screenings are kept.</summary>
public record CancelSeatHoldRequest(Guid ScheduledMovieShowId, DateOnly ScreeningDate);
