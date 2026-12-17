#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Catalog.DomainEvents;

public record MovieShowingEndedEvent(Guid MovieId, string MovieTitle, DateTime EndDate) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DomainClock.UtcNow;
}