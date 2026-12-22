#region

using CinemaTicketingSystem.Application.Contracts.Events;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Interceptors;

/// <summary>
///     Dispatches the domain events of the tracked aggregates right before the changes are written. Handlers run
///     in the same DbContext, so whatever they change (other aggregates) is committed in the same transaction as
///     the aggregate that raised the event. Integration events are not handled here; see
///     <see cref="IntegrationEventsToOutboxInterceptor" />.
/// </summary>
internal class DomainEventsInterceptor(IDomainEventMediator? domainEventMediator, IEventFeed? eventFeed = null)
    : SaveChangesInterceptor
{
    /// <summary>A handler may raise further events; this stops an accidental endless chain.</summary>
    private const int MaxDispatchRounds = 10;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = new())
    {
        if (domainEventMediator is null || eventData.Context is null)
            return await base.SavingChangesAsync(eventData, result, cancellationToken);

        for (int round = 0; round < MaxDispatchRounds; round++)
        {
            List<(IAggregateRoot Source, IDomainEvent Event)> events = TakeDomainEvents(eventData.Context);
            if (events.Count == 0) break;

            foreach ((IAggregateRoot source, IDomainEvent domainEvent) in events)
            {
                // The live feed of the web app; it shows the aggregate that raised the event.
                eventFeed?.RecordDomainEvent(domainEvent, source.GetType());
                await domainEventMediator.PublishAsync(domainEvent, cancellationToken);
            }
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static List<(IAggregateRoot Source, IDomainEvent Event)> TakeDomainEvents(DbContext context)
    {
        List<IAggregateRoot> aggregates = [.. context.ChangeTracker
            .Entries<IAggregateRoot>()
            .Where(entry => entry.Entity.DomainEvents.Count > 0)
            .Select(entry => entry.Entity)];

        List<(IAggregateRoot Source, IDomainEvent Event)> events = [];

        foreach (IAggregateRoot aggregate in aggregates)
        {
            events.AddRange(aggregate.DomainEvents.Select(domainEvent => (aggregate, domainEvent)));
            aggregate.ClearDomainEvents();
        }

        return events;
    }
}
