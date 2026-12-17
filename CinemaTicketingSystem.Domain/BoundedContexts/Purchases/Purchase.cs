#region

using Ardalis.GuardClauses;
using CinemaTicketingSystem.Domain.BoundedContexts.Purchases.DomainEvents;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Purchases;

public class Purchase : AggregateRoot<Guid>
{
    protected Purchase()
    {
    }

    public Purchase(PayerId payerId, Price totalPrice, Guid ticketIssuanceId)
    {
        Id = Guid.CreateVersion7();
        PayerId = Guard.Against.Null(payerId, nameof(payerId));
        TotalPrice = Guard.Against.Null(totalPrice, nameof(totalPrice));
        TicketIssuanceId = Guard.Against.Default(ticketIssuanceId, nameof(ticketIssuanceId));
        Created = DomainClock.UtcNow;


        AddDomainEvent(new PurchaseCreatedEvent(Id, payerId.Value, ticketIssuanceId, totalPrice.Amount,
            totalPrice.Currency));
    }

    public PayerId PayerId { get; private set; } = null!;

    public Price TotalPrice { get; private set; } = null!;

    public Guid TicketIssuanceId { get; private set; }

    public DateTime Created { get; private set; }
}