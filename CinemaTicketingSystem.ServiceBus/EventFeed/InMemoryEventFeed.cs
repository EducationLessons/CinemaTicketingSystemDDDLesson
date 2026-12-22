using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using CinemaTicketingSystem.Application.Contracts.Events;
using CinemaTicketingSystem.SharedKernel;

namespace CinemaTicketingSystem.Infrastructure.Messaging.EventFeed;

/// <summary>
///     The last <see cref="Capacity" /> events of the whole system, kept in memory. All bounded contexts run in one
///     process, so this one instance sees every event. Each watcher gets its own channel of new entries.
/// </summary>
public sealed class InMemoryEventFeed(EventListenerCatalog catalog) : IEventFeed
{
    public const int Capacity = 200;

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly object _gate = new();
    private readonly Queue<EventFeedEntry> _entries = new();
    private readonly List<Channel<EventFeedEntry>> _watchers = [];
    private long _sequence;

    public string BootId { get; } = Guid.NewGuid().ToString("N")[..8];

    public void RecordDomainEvent(object domainEvent, Type sourceAggregate)
    {
        Type eventType = domainEvent.GetType();
        string payload = JsonSerializer.Serialize(domainEvent, eventType, SerializerOptions);

        Append(sequence => new EventFeedEntry(sequence, DomainClock.UtcNow, EventKind.Domain, EventStage.Raised,
            eventType.Name, BoundedContextNames.Of(sourceAggregate), sourceAggregate.Name, payload,
            catalog.For(EventKind.Domain, eventType.Name), null, null));
    }

    public void RecordIntegrationEvent(EventStage stage, string eventName, string payload, Guid correlationId,
        Type? sourceAggregate = null, string? handledBy = null)
    {
        Append(sequence => new EventFeedEntry(sequence, DomainClock.UtcNow, EventKind.Integration, stage, eventName,
            sourceAggregate is null ? null : BoundedContextNames.Of(sourceAggregate), sourceAggregate?.Name, payload,
            catalog.For(EventKind.Integration, eventName), correlationId, handledBy));
    }

    public IReadOnlyList<EventFeedEntry> Recent()
    {
        lock (_gate)
        {
            return [.. _entries];
        }
    }

    public async IAsyncEnumerable<EventFeedEntry> WatchAsync(long afterSequence,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Channel<EventFeedEntry> channel = Channel.CreateUnbounded<EventFeedEntry>(
            new UnboundedChannelOptions { SingleReader = true });
        List<EventFeedEntry> backlog;

        // Backlog and subscription are taken together, so no entry falls between them.
        lock (_gate)
        {
            backlog = [.. _entries.Where(entry => entry.Sequence > afterSequence)];
            _watchers.Add(channel);
        }

        try
        {
            foreach (EventFeedEntry entry in backlog) yield return entry;

            await foreach (EventFeedEntry entry in channel.Reader.ReadAllAsync(cancellationToken))
                yield return entry;
        }
        finally
        {
            lock (_gate)
            {
                _watchers.Remove(channel);
            }
        }
    }

    private void Append(Func<long, EventFeedEntry> create)
    {
        lock (_gate)
        {
            EventFeedEntry entry = create(++_sequence);
            _entries.Enqueue(entry);
            while (_entries.Count > Capacity) _entries.Dequeue();

            foreach (Channel<EventFeedEntry> watcher in _watchers) watcher.Writer.TryWrite(entry);
        }
    }
}
