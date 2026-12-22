#region

using System.Text;
using CinemaTicketingSystem.Application.Contracts.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

/// <summary>
///     Declares one durable queue per subscription and dispatches incoming messages to the handlers. An event with
///     two subscribers has two queues bound to the same routing key, so each subscriber gets its own copy.
///     The topology is declared in <see cref="StartAsync" />, so the queues exist before the first request is served.
///     A message whose handler keeps failing is moved to the dead-letter queue instead of being dropped.
/// </summary>
public sealed class RabbitMqConsumerHostedService(
    RabbitMqConnection rabbitMqConnection,
    IEnumerable<IntegrationEventSubscription> subscriptions,
    IServiceScopeFactory serviceScopeFactory,
    IEventFeed eventFeed,
    ILogger<RabbitMqConsumerHostedService> logger) : IHostedService
{
    private const ushort PrefetchCount = 10;
    private const int MaxHandlingAttempts = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(300);
    private IChannel? _channel;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        IConnection connection = await rabbitMqConnection.GetAsync(cancellationToken);
        _channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await _channel.BasicQosAsync(0, PrefetchCount, false, cancellationToken);

        RabbitMqOptions options = rabbitMqConnection.Options;

        await _channel.ExchangeDeclareAsync(options.DeadLetterExchangeName, ExchangeType.Fanout, true,
            cancellationToken: cancellationToken);
        await _channel.QueueDeclareAsync(options.DeadLetterQueueName, true, false, false,
            cancellationToken: cancellationToken);
        await _channel.QueueBindAsync(options.DeadLetterQueueName, options.DeadLetterExchangeName, string.Empty,
            cancellationToken: cancellationToken);

        Dictionary<string, object?> queueArguments = new()
        {
            ["x-dead-letter-exchange"] = options.DeadLetterExchangeName
        };

        HashSet<string> declaredQueues = [];

        foreach (IntegrationEventSubscription subscription in subscriptions)
        {
            string queueName = subscription.QueueName(options.QueuePrefix);

            // Two handlers on one queue would compete for the messages: each would see only some of them.
            if (!declaredQueues.Add(queueName))
                throw new InvalidOperationException(
                    $"Queue '{queueName}' has more than one handler. Give the second subscription a subscriber name.");

            await _channel.QueueDeclareAsync(queueName, true, false, false, queueArguments,
                cancellationToken: cancellationToken);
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
        string eventName = subscription.EventType.Name;
        string? messageId = eventArgs.BasicProperties.MessageId;

        logger.LogInformation("[IntegrationEvent] {EventName} received from RabbitMQ ({MessageId})", eventName,
            messageId);

        for (int attempt = 1; attempt <= MaxHandlingAttempts; attempt++)
            try
            {
                // A new scope per attempt: a failed attempt must not leave half-changed entities behind.
                await using AsyncServiceScope scope = serviceScopeFactory.CreateAsyncScope();
                string handlerName = await subscription.DispatchAsync(scope.ServiceProvider, eventArgs.Body,
                    eventArgs.CancellationToken);

                await channel.BasicAckAsync(eventArgs.DeliveryTag, false, eventArgs.CancellationToken);

                logger.LogInformation("[IntegrationEvent] {EventName} handled by {Handler} ({MessageId})", eventName,
                    handlerName, messageId);

                // The message id is the outbox id, so the feed can put this stage on the event's own card.
                if (Guid.TryParse(messageId, out Guid outboxId))
                    eventFeed.RecordIntegrationEvent(EventStage.Handled, eventName,
                        Encoding.UTF8.GetString(eventArgs.Body.Span), outboxId, handledBy: handlerName);
                return;
            }
            catch (Exception exception) when (attempt < MaxHandlingAttempts)
            {
                logger.LogWarning(exception,
                    "[IntegrationEvent] {EventName} handling failed ({MessageId}, attempt {Attempt}/{MaxAttempts}); retrying",
                    eventName, messageId, attempt, MaxHandlingAttempts);

                await Task.Delay(RetryDelay * attempt, eventArgs.CancellationToken);
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "[IntegrationEvent] {EventName} handling failed {MaxAttempts} times ({MessageId}); moved to {DeadLetterQueue}",
                    eventName, MaxHandlingAttempts, messageId, rabbitMqConnection.Options.DeadLetterQueueName);

                // Not requeued: the queue's dead-letter exchange routes it to the dead-letter queue.
                await channel.BasicNackAsync(eventArgs.DeliveryTag, false, false, eventArgs.CancellationToken);
            }
    }
}
