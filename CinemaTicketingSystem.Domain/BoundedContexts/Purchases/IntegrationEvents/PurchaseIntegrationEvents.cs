#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Purchases.IntegrationEvents;

/// <summary>Purchases -> Ticketing: the tickets of an issuance were paid.</summary>
public record PurchaseCreatedIntegrationEvent(Guid PurchaseId, Guid PayerId, Guid TicketIssuanceId)
    : IIntegrationEvent;
