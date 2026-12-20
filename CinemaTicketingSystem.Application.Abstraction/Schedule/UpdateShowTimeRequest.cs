namespace CinemaTicketingSystem.Application.Contracts.Schedule;

/// <param name="EndTime">Optional; derived from the movie's duration when omitted.</param>
public record UpdateShowTimeRequest(TimeOnly StartTime, TimeOnly? EndTime = null);
