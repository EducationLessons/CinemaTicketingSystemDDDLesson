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

    /// <summary>Queue names are built as "{QueuePrefix}.{EventTypeName}".</summary>
    public string QueuePrefix { get; set; } = "cinema-ticketing";
}
