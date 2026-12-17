#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Purchases.DomainEvents;

public record PurchaseCreatedEvent(Guid PurchaseId, Guid PayerId, Guid TicketIssuanceId, decimal Amount, string Currency)
    : IDomainEvent;
