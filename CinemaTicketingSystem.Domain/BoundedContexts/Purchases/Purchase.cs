#region

using Ardalis.GuardClauses;
using CinemaTicketingSystem.Domain.BoundedContexts.Purchases.DomainEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Purchases.IntegrationEvents;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Purchases;

public enum PurchaseStatus
{
    Completed,
    Refunded
}

/// <summary>A payment that the payment provider accepted.</summary>
public class Purchase : AggregateRoot<Guid>
{
    protected Purchase()
    {
    }

    public Purchase(PayerId payerId, Price totalPrice, Guid ticketIssuanceId, string paymentReference)
    {
        Id = Guid.CreateVersion7();
        PayerId = Guard.Against.Null(payerId, nameof(payerId));
        TotalPrice = Guard.Against.Null(totalPrice, nameof(totalPrice)).Copy();
        TicketIssuanceId = Guard.Against.Default(ticketIssuanceId, nameof(ticketIssuanceId));
        PaymentReference = Guard.Against.NullOrWhiteSpace(paymentReference, nameof(paymentReference));
        Created = DomainClock.UtcNow;
        Status = PurchaseStatus.Completed;

        // Ticketing confirms the paid tickets.
        AddIntegrationEvent(new PurchaseCreatedIntegrationEvent(Id, payerId.Value, ticketIssuanceId));
    }

    public PayerId PayerId { get; private set; } = null!;

    public Price TotalPrice { get; private set; } = null!;

    public Guid TicketIssuanceId { get; private set; }

    /// <summary>The provider's id of the charge; needed to refund it.</summary>
    public string PaymentReference { get; private set; } = null!;

    public PurchaseStatus Status { get; private set; }

    public DateTime Created { get; private set; }

    public DateTime? RefundedAt { get; private set; }

    /// <summary>Idempotent: refunding a refunded purchase changes nothing and raises no event.</summary>
    public void Refund(string reason)
    {
        if (Status == PurchaseStatus.Refunded) return;

        Status = PurchaseStatus.Refunded;
        RefundedAt = DomainClock.UtcNow;
        AddDomainEvent(new PurchaseRefundedEvent(Id, PayerId.Value, TicketIssuanceId, reason));
    }
}
