namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;

public enum HoldStatus
{
    /// <summary>Seat is selected; the customer has not confirmed the selection yet.</summary>
    Pending = 0,

    /// <summary>Selection is confirmed; the seat can be turned into a reservation or a ticket.</summary>
    Confirmed = 1,

    Expired = 2
}
