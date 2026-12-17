#region

using CinemaTicketingSystem.SharedKernel;
using RabbitMQ.Client;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

public class IntegrationEventBus(RabbitMqConnection rabbitMqConnection) : IIntegrationEventBus
{
    private static readonly CreateChannelOptions PublisherChannelOptions = new(true, true);

    public async Task PublishAsync(string eventName, ReadOnlyMemory<byte> body, string messageId,
        CancellationToken cancellationToken = default)
    {
        BasicProperties properties = new()
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            MessageId = messageId,
            Type = eventName
        };

        IConnection connection = await rabbitMqConnection.GetAsync(cancellationToken);

        // A channel is not safe for concurrent publishes; a short-lived one per publish keeps the bus thread-safe.
        // Publisher confirmations make the await below complete only after the broker accepted the message.
        await using IChannel channel = await connection.CreateChannelAsync(PublisherChannelOptions, cancellationToken);
        await channel.BasicPublishAsync(rabbitMqConnection.Options.ExchangeName, eventName, false, properties, body,
            cancellationToken);
    }
}
