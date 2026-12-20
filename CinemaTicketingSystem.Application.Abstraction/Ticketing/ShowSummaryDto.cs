namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

/// <summary>A show that can still be booked, as the "now showing" list presents it.</summary>
/// <param name="MovieTitle">Null until Catalog's movie has reached Ticketing.</param>
/// <param name="FirstBookableDate">The first screening day whose start is still ahead.</param>
public record ShowSummaryDto(
    Guid ScheduledMovieShowId,
    Guid MovieId,
    string? MovieTitle,
    TimeOnly StartTime,
    TimeOnly EndTime,
    PriceDto TicketPrice,
    int HallSeatCount,
    DateOnly FirstBookableDate,
    DateOnly LastScreeningDate);
