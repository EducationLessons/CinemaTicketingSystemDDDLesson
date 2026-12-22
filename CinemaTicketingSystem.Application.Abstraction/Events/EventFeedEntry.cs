using System.Text.Json.Serialization;

namespace CinemaTicketingSystem.Application.Contracts.Events;

[JsonConverter(typeof(JsonStringEnumConverter<EventKind>))]
public enum EventKind
{
    Domain,
    Integration
}

/// <summary>
///     Where an event is on its way. A domain event is only <see cref="Raised" />; an integration event goes
///     through the outbox, the broker and each subscriber's handler.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<EventStage>))]
public enum EventStage
{
    Raised,
    StoredInOutbox,
    Published,
    Handled
}

/// <summary>A handler that receives the event, and the bounded context it belongs to.</summary>
public sealed record EventListenerInfo(string Handler, string BoundedContext);

/// <summary>One line of the live event feed the web app shows to students.</summary>
/// <param name="Sequence">Increases by one per entry; the SSE event id, so a reconnecting client can resume.</param>
/// <param name="CorrelationId">The outbox id of an integration event, the same in each of its stages.</param>
/// <param name="HandledBy">The handler that processed the message, for <see cref="EventStage.Handled" />.</param>
public sealed record EventFeedEntry(
    long Sequence,
    DateTime OccurredAtUtc,
    EventKind Kind,
    EventStage Stage,
    string EventName,
    string? SourceBoundedContext,
    string? SourceAggregate,
    string Payload,
    IReadOnlyList<EventListenerInfo> Listeners,
    Guid? CorrelationId,
    string? HandledBy);

/// <summary>
///     Records the events of the whole system as they happen, so they can be watched live. In memory only: the
///     feed is a teaching aid, not a store.
/// </summary>
public interface IEventFeed
{
    /// <summary>Different each time the process starts, because sequences then start again at 1.</summary>
    string BootId { get; }

    void RecordDomainEvent(object domainEvent, Type sourceAggregate);

    void RecordIntegrationEvent(EventStage stage, string eventName, string payload, Guid correlationId,
        Type? sourceAggregate = null, string? handledBy = null);

    /// <summary>The entries still kept, oldest first.</summary>
    IReadOnlyList<EventFeedEntry> Recent();

    /// <summary>The kept entries after <paramref name="afterSequence" />, then every new entry as it is recorded.</summary>
    IAsyncEnumerable<EventFeedEntry> WatchAsync(long afterSequence, CancellationToken cancellationToken);
}

/// <summary>
///     The SSE event id: "{bootId}:{sequence}". A client that reconnects sends it back as Last-Event-ID; after a
///     restart the boot id no longer matches, and the client gets the whole backlog instead of a silent gap.
/// </summary>
public static class EventStreamCursor
{
    public static string Format(string bootId, long sequence) => $"{bootId}:{sequence}";

    public static long ResumeAfter(string? lastEventId, string bootId, long fallback)
    {
        if (string.IsNullOrEmpty(lastEventId)) return fallback;

        int colon = lastEventId.LastIndexOf(':');
        return colon > 0 && lastEventId[..colon] == bootId &&
               long.TryParse(lastEventId[(colon + 1)..], out long sequence)
            ? sequence
            : 0;
    }
}
