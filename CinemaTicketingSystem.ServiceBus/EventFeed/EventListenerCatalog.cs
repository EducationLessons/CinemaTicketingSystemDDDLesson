using CinemaTicketingSystem.Application.Contracts.Events;

namespace CinemaTicketingSystem.Infrastructure.Messaging.EventFeed;

/// <summary>
///     Who listens to which event. Filled while the handlers are registered, so it can never disagree with what
///     actually runs. Read-only once the application has started.
/// </summary>
public sealed class EventListenerCatalog
{
    private readonly Dictionary<(EventKind Kind, string EventName), List<EventListenerInfo>> _listeners = [];

    public void Add(EventKind kind, Type eventType, Type handlerType)
    {
        (EventKind, string) key = (kind, eventType.Name);
        if (!_listeners.TryGetValue(key, out List<EventListenerInfo>? listeners))
            _listeners[key] = listeners = [];

        EventListenerInfo listener = new(handlerType.Name, BoundedContextNames.Of(handlerType) ?? "?");
        if (!listeners.Contains(listener)) listeners.Add(listener);
    }

    public IReadOnlyList<EventListenerInfo> For(EventKind kind, string eventName)
    {
        return _listeners.TryGetValue((kind, eventName), out List<EventListenerInfo>? listeners) ? listeners : [];
    }
}
