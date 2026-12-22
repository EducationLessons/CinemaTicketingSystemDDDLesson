using System.Net;

namespace CinemaTicketingSystem.Web.Services;

// The web app's view of the API's contracts. It keeps its own copies so it depends on the HTTP API only.

public sealed record ApiResult<T>(HttpStatusCode Status, T? Data, string? Error)
{
    public bool IsSuccess => (int)Status is >= 200 and < 300;
    public bool IsUnauthorized => Status == HttpStatusCode.Unauthorized;
}

public sealed record Money(decimal Amount, string Currency)
{
    public override string ToString()
    {
        return $"{Amount:N2} {(Currency == "TRY" ? "₺" : Currency)}";
    }
}

public sealed record Seat(string Row, int Number)
{
    public string Code => $"{Row}:{Number}";
    public string Label => $"{Row}{Number}";

    public static Seat? Parse(string code)
    {
        string[] parts = code.Split(':');
        return parts.Length == 2 && int.TryParse(parts[1], out int number) ? new Seat(parts[0], number) : null;
    }
}

public sealed record ApiSignIn(string AccessToken, DateTime AccessTokenExpiration);

public sealed record ShowSummary(
    Guid ScheduledMovieShowId,
    Guid MovieId,
    string? MovieTitle,
    TimeOnly StartTime,
    TimeOnly EndTime,
    Money TicketPrice,
    int HallSeatCount,
    DateOnly FirstBookableDate,
    DateOnly LastScreeningDate);

public sealed record ShowSeat(string Row, int Number, bool IsAvailable)
{
    public string Code => $"{Row}:{Number}";
    public string Label => $"{Row}{Number}";
}

/// <summary>A seat the customer holds right now. <see cref="SecondsLeft" /> is counted by the API.</summary>
public sealed record MySeatHold(string Row, int Number, string Status, int SecondsLeft)
{
    public string Code => $"{Row}:{Number}";
    public string Label => $"{Row}{Number}";
    public bool IsConfirmed => Status == "Confirmed";
}

public sealed record SeatMap(
    Guid ScheduledMovieShowId,
    string? MovieTitle,
    DateOnly ScreeningDate,
    TimeOnly StartTime,
    TimeOnly EndTime,
    Money TicketPrice,
    int AvailableSeatCount,
    List<ShowSeat> Seats);

public sealed record MyIssuance(
    Guid TicketIssuanceId,
    Guid ScheduledMovieShowId,
    string? MovieTitle,
    DateOnly ScreeningDate,
    TimeOnly? StartTime,
    string Status,
    Money TotalPrice,
    DateTime? PaymentDueUtc,
    Guid? ReservationId,
    List<Seat> Seats);

public sealed record MyReservation(
    Guid ReservationId,
    Guid ScheduledMovieShowId,
    string? MovieTitle,
    DateOnly ScreeningDate,
    TimeOnly? StartTime,
    string Status,
    DateTime? ExpirationTime,
    Money? TicketPrice,
    List<Seat> Seats);

public sealed record PaymentCard(string Number, string HolderName, string Expiration, string SecurityCode);

public static class IssuanceStatus
{
    public const string AwaitingPayment = "AwaitingPayment";
    public const string Paid = "Paid";
    public const string PaymentOverdue = "PaymentOverdue";
    public const string Cancelled = "Cancelled";
}
