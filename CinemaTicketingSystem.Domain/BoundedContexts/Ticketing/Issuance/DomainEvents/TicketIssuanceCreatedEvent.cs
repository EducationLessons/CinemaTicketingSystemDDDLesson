#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.DomainEvents;

public record TicketIssuanceCreatedEvent(
    Guid TicketIssuanceId,
    Guid ScheduledMovieShowId,
    Guid CustomerId,
    DateOnly ScreeningDate) : IDomainEvent;
