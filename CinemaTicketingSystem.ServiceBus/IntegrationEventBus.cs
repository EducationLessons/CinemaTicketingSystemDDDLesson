#region

using System.Text.Json;
using CinemaTicketingSystem.SharedKernel;
using RabbitMQ.Client;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

public class IntegrationEventBus(RabbitMqConnection rabbitMqConnection) : IIntegrationEventBus
{
    private static readonly CreateChannelOptions PublisherChannelOptions = new(true, true);

    public async Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent
    {
        // Callers may publish through the IIntegrationEvent interface, so the runtime type decides the contract.
        Type eventType = integrationEvent.GetType();
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(integrationEvent, eventType,
            IntegrationEventSerializer.Options);

        BasicProperties properties = new()
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            MessageId = Guid.CreateVersion7().ToString(),
            Type = eventType.FullName
        };

        IConnection connection = await rabbitMqConnection.GetAsync(cancellationToken);

        // A channel is not safe for concurrent publishes; a short-lived one per publish keeps the bus thread-safe.
        // Publisher confirmations make the await below complete only after the broker accepted the message.
        await using IChannel channel = await connection.CreateChannelAsync(PublisherChannelOptions, cancellationToken);
        await channel.BasicPublishAsync(rabbitMqConnection.Options.ExchangeName,
            IntegrationEventSerializer.RoutingKeyOf(eventType), false, properties, body, cancellationToken);
    }
}
