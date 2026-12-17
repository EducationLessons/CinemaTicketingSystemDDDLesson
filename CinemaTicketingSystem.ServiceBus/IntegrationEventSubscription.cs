#region

using System.Text.Json;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

/// <summary>
///     Binds an integration event type to the code that deserializes a message and hands it to its handler.
/// </summary>
public sealed record IntegrationEventSubscription(
    Type EventType,
    Func<IServiceProvider, ReadOnlyMemory<byte>, CancellationToken, Task> DispatchAsync)
{
    public string RoutingKey => IntegrationEventSerializer.RoutingKeyOf(EventType);
}

internal static class IntegrationEventSerializer
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string RoutingKeyOf(Type eventType)
    {
        return eventType.Name;
    }
}
