#region

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

/// <summary>
///     Declares one durable queue per subscribed integration event and dispatches incoming messages to the handlers.
///     The topology is declared in <see cref="StartAsync" />, so the queues exist before the first request is served.
/// </summary>
public sealed class RabbitMqConsumerHostedService(
    RabbitMqConnection rabbitMqConnection,
    IEnumerable<IntegrationEventSubscription> subscriptions,
    IServiceScopeFactory serviceScopeFactory,
    ILogger<RabbitMqConsumerHostedService> logger) : IHostedService
{
    private const ushort PrefetchCount = 10;
    private IChannel? _channel;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        IConnection connection = await rabbitMqConnection.GetAsync(cancellationToken);
        _channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await _channel.BasicQosAsync(0, PrefetchCount, false, cancellationToken);

        RabbitMqOptions options = rabbitMqConnection.Options;

        foreach (IntegrationEventSubscription subscription in subscriptions)
        {
            string queueName = $"{options.QueuePrefix}.{subscription.RoutingKey}";

            await _channel.QueueDeclareAsync(queueName, true, false, false, cancellationToken: cancellationToken);
            await _channel.QueueBindAsync(queueName, options.ExchangeName, subscription.RoutingKey,
                cancellationToken: cancellationToken);

            AsyncEventingBasicConsumer consumer = new(_channel);
            consumer.ReceivedAsync += (_, eventArgs) => OnReceivedAsync(subscription, eventArgs);

            await _channel.BasicConsumeAsync(queueName, false, consumer, cancellationToken);

            logger.LogInformation("Consuming {EventType} from queue {Queue}", subscription.EventType.Name, queueName);
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is null) return;

        await _channel.CloseAsync(cancellationToken);
        await _channel.DisposeAsync();
        _channel = null;
    }

    private async Task OnReceivedAsync(IntegrationEventSubscription subscription, BasicDeliverEventArgs eventArgs)
    {
        IChannel channel = _channel!;

        try
        {
            await using AsyncServiceScope scope = serviceScopeFactory.CreateAsyncScope();
            await subscription.DispatchAsync(scope.ServiceProvider, eventArgs.Body, eventArgs.CancellationToken);

            await channel.BasicAckAsync(eventArgs.DeliveryTag, false, eventArgs.CancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Handling {EventType} failed (message {MessageId})",
                subscription.EventType.Name, eventArgs.BasicProperties.MessageId);

            // Not requeued: a message that fails once would fail forever and block the queue.
            await channel.BasicNackAsync(eventArgs.DeliveryTag, false, false, eventArgs.CancellationToken);
        }
    }
}
