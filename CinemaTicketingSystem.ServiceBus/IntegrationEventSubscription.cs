#region

using System.Text.Json;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

/// <summary>
///     Binds an integration event type to the code that deserializes a message and hands it to its handler.
///     The delegate returns the name of the handler that processed the message.
/// </summary>
public sealed record IntegrationEventSubscription(
    Type EventType,
    Func<IServiceProvider, ReadOnlyMemory<byte>, CancellationToken, Task<string>> DispatchAsync)
{
    public string RoutingKey => EventType.Name;
}

internal static class IntegrationEventSerializer
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
