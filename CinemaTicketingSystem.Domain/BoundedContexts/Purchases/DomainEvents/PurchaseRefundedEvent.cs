#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Purchases.DomainEvents;

public record PurchaseRefundedEvent(Guid PurchaseId, Guid PayerId, Guid TicketIssuanceId, string Reason) : IDomainEvent;
