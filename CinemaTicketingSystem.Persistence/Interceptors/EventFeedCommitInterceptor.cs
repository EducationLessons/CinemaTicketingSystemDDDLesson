#region

using CinemaTicketingSystem.Application.Contracts.Events;
using Microsoft.EntityFrameworkCore.Diagnostics;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Interceptors;

/// <summary>
///     Holds the feed entries of one save until the database has written it. An event of a save that fails, for
///     example a second hold on the same seat that breaks the unique index, never reaches the feed: it never
///     happened. Registered first, so every save starts with an empty buffer.
/// </summary>
internal sealed class PendingEventFeed(IEventFeed feed) : IEventFeed
{
    private readonly List<Action<IEventFeed>> _pending = [];

    public string BootId => feed.BootId;

    public void RecordDomainEvent(object domainEvent, Type sourceAggregate)
    {
        _pending.Add(target => target.RecordDomainEvent(domainEvent, sourceAggregate));
    }

    public void RecordIntegrationEvent(EventStage stage, string eventName, string payload, Guid correlationId,
        Type? sourceAggregate = null, string? handledBy = null)
    {
        _pending.Add(target =>
            target.RecordIntegrationEvent(stage, eventName, payload, correlationId, sourceAggregate, handledBy));
    }

    public IReadOnlyList<EventFeedEntry> Recent() => feed.Recent();

    public IAsyncEnumerable<EventFeedEntry> WatchAsync(long afterSequence, CancellationToken cancellationToken) =>
        feed.WatchAsync(afterSequence, cancellationToken);

    public void Commit()
    {
        foreach (Action<IEventFeed> record in _pending) record(feed);
        _pending.Clear();
    }

    public void Discard() => _pending.Clear();
}

internal sealed class EventFeedCommitInterceptor(PendingEventFeed pending) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        pending.Discard();
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = new())
    {
        pending.Discard();
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        pending.Commit();
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = new())
    {
        pending.Commit();
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        pending.Discard();
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData,
        CancellationToken cancellationToken = new())
    {
        pending.Discard();
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }
}
