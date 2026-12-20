namespace CinemaTicketingSystem.Infrastructure.Persistence.Outbox;

/// <summary>
///     An integration event waiting to be sent to the broker. It is written in the same transaction as the
///     business change that caused it (transactional outbox).
/// </summary>
public class OutboxMessage
{
    private OutboxMessage()
    {
    }

    public OutboxMessage(string eventName, string payload, DateTime occurredOnUtc)
    {
        Id = Guid.CreateVersion7();
        EventName = eventName;
        Payload = payload;
        OccurredOnUtc = occurredOnUtc;
    }

    public Guid Id { get; private set; }
    public string EventName { get; private set; } = null!;
    // Event payload is serialized JSON of unbounded size, so nvarchar(max) is intended.
    // ReSharper disable once EntityFramework.ModelValidation.UnlimitedStringLength
    public string Payload { get; private set; } = null!;
    public DateTime OccurredOnUtc { get; private set; }
    public DateTime? ProcessedOnUtc { get; private set; }
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }
}
