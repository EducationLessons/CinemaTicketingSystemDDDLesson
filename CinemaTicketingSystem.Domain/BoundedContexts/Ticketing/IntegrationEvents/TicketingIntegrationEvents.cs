#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.IntegrationEvents;

/// <summary>Ticketing -> Purchases: tickets were issued and wait to be paid until <paramref name="PaymentDueUtc" />.</summary>
public record TicketIssuanceCreatedIntegrationEvent(
    Guid TicketIssuanceId,
    Guid CustomerId,
    decimal Amount,
    string Currency,
    DateTime PaymentDueUtc) : IIntegrationEvent;

/// <summary>Ticketing -> Purchases: an unpaid issuance was cancelled; it can no longer be paid.</summary>
public record TicketIssuanceCancelledIntegrationEvent(Guid TicketIssuanceId) : IIntegrationEvent;

/// <summary>
///     Ticketing -> Purchases: a payment arrived for tickets that could not be confirmed (the issuance had been
///     cancelled meanwhile). Purchases answers with a refund.
/// </summary>
public record PurchaseRejectedIntegrationEvent(Guid PurchaseId, Guid TicketIssuanceId, string Reason)
    : IIntegrationEvent;
