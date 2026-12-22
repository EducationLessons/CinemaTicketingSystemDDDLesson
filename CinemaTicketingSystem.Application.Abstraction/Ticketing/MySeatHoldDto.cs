namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

/// <summary>A seat the signed-in customer holds right now, for the countdown on the seat map.</summary>
/// <param name="Status">"Pending" until the customer confirms the hold, then "Confirmed".</param>
/// <param name="SecondsLeft">Counted by the server, so the browser's clock and time zone do not matter.</param>
public record MySeatHoldDto(string Row, int Number, string Status, int SecondsLeft);
