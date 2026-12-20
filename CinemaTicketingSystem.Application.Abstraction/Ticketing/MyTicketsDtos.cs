namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

/// <summary>The states a customer sees for a ticket issuance.</summary>
public static class MyIssuanceStatus
{
    public const string AwaitingPayment = "AwaitingPayment";
    public const string Paid = "Paid";
    public const string PaymentOverdue = "PaymentOverdue";
    public const string Cancelled = "Cancelled";
}

/// <param name="ReservationId">Set when the tickets were issued from a reservation.</param>
public record MyIssuanceDto(
    Guid TicketIssuanceId,
    Guid ScheduledMovieShowId,
    string? MovieTitle,
    DateOnly ScreeningDate,
    TimeOnly? StartTime,
    string Status,
    PriceDto TotalPrice,
    DateTime? PaymentDueUtc,
    Guid? ReservationId,
    List<SeatPositionDto> Seats);

/// <param name="Status">Created, Confirmed, Completed, Cancelled or Expired.</param>
/// <param name="TicketPrice">The price of one seat of the show, when Ticketing knows the show.</param>
public record MyReservationDto(
    Guid ReservationId,
    Guid ScheduledMovieShowId,
    string? MovieTitle,
    DateOnly ScreeningDate,
    TimeOnly? StartTime,
    string Status,
    DateTime? ExpirationTime,
    PriceDto? TicketPrice,
    List<SeatPositionDto> Seats);

public interface IMyTicketsAppService
{
    Task<AppResult<List<MyIssuanceDto>>> GetIssuances();

    Task<AppResult<List<MyReservationDto>>> GetReservations();
}
