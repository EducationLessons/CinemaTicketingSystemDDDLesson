#region

using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.DomainEvents;

public record TicketIssuanceConfirmedEvent(
    Guid TicketIssuanceId,
    Guid CustomerId,
    Guid ScheduledMovieShowId,
    DateOnly ScreeningDate,
    List<SeatPosition> SeatPositions,
    Guid? ReservationId) : IDomainEvent;
