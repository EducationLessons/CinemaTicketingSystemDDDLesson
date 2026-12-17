namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;

/// <summary>
///     The time rules of a reservation, in one place. A reservation can be made until
///     <see cref="BookingCutoffHours" /> before the show and is kept until <see cref="ExpiresBeforeShowHours" />
///     before the show; the cutoff is the larger one, so a new reservation is never born expired.
/// </summary>
public static class ReservationRules
{
    /// <summary>A reservation cannot be created or confirmed later than this many hours before the show.</summary>
    public const int BookingCutoffHours = 6;

    /// <summary>A confirmed reservation that is not turned into tickets expires this many hours before the show.</summary>
    public const int ExpiresBeforeShowHours = 4;
}
