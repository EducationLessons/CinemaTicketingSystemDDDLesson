namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

/// <summary>What a customer looks at before choosing a seat: the show and every seat of its hall.</summary>
/// <param name="MovieTitle">Null until Catalog's movie has reached Ticketing.</param>
public record GetShowSeatsResponse(
    Guid ScheduledMovieShowId,
    Guid MovieId,
    string? MovieTitle,
    DateOnly ScreeningDate,
    TimeOnly StartTime,
    TimeOnly EndTime,
    PriceDto TicketPrice,
    int AvailableSeatCount,
    List<ShowSeatDto> Seats);

/// <param name="IsAvailable">False when the seat is sold, being bought, reserved or held.</param>
public record ShowSeatDto(string Row, int Number, bool IsAvailable);
