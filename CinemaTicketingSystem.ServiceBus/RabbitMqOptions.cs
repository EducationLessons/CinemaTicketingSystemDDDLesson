namespace CinemaTicketingSystem.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";

    /// <summary>Direct exchange every integration event is published to; the routing key is the event type name.</summary>
    public string ExchangeName { get; set; } = "cinema-ticketing.integration-events";

    /// <summary>Queue names are built as "{QueuePrefix}.{EventTypeName}" (plus ".{Subscriber}" when named).</summary>
    public string QueuePrefix { get; set; } = "cinema-ticketing";

    /// <summary>Fanout exchange a queue sends a message to when its handler failed on every attempt.</summary>
    public string DeadLetterExchangeName { get; set; } = "cinema-ticketing.dead-letter";

    public string DeadLetterQueueName { get; set; } = "cinema-ticketing.dead-letter";
}
