namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;

public enum ReservationStatus
{
    Created,
    Confirmed,
    Cancelled,
    Expired,

    /// <summary>The tickets of the reservation were paid.</summary>
    Completed
}