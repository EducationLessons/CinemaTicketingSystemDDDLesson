namespace CinemaTicketingSystem.SharedKernel.AggregateRoot;

public interface IAggregateRoot
{
    /// <summary>Handled in-process, in the same transaction, by the aggregate's own bounded context.</summary>
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    /// <summary>
    ///     Published to the other bounded contexts. Written to the outbox in the same transaction as the aggregate,
    ///     then sent to the message broker.
    /// </summary>
    IReadOnlyCollection<IIntegrationEvent> IntegrationEvents { get; }

    void ClearDomainEvents();
    void AddDomainEvent(IDomainEvent eventData);

    void ClearIntegrationEvents();
    void AddIntegrationEvent(IIntegrationEvent eventData);
}
