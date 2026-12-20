#region

using System.Text.Json;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

/// <summary>
///     Binds an integration event type to the code that deserializes a message and hands it to its handler.
///     The delegate returns the name of the handler that processed the message. An event can have several
///     subscriptions; each one has its own queue, so every subscriber gets its own copy of the message.
/// </summary>
public sealed record IntegrationEventSubscription(
    Type EventType,
    Func<IServiceProvider, ReadOnlyMemory<byte>, CancellationToken, Task<string>> DispatchAsync,
    string? Subscriber = null)
{
    public string RoutingKey => EventType.Name;

    /// <summary>"{prefix}.{EventTypeName}", followed by ".{Subscriber}" when the subscription is named.</summary>
    public string QueueName(string queuePrefix)
    {
        return Subscriber is null ? $"{queuePrefix}.{RoutingKey}" : $"{queuePrefix}.{RoutingKey}.{Subscriber}";
    }
}

internal static class IntegrationEventSerializer
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
