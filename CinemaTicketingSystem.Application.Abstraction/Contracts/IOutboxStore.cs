namespace CinemaTicketingSystem.Application.Contracts.Contracts;

public record OutboxEnvelope(Guid Id, string EventName, string Payload, int Attempts);

/// <summary>Read side of the outbox, used by the background publisher.</summary>
public interface IOutboxStore
{
    Task<IReadOnlyList<OutboxEnvelope>> GetPendingAsync(int batchSize, CancellationToken cancellationToken = default);

    Task MarkPublishedAsync(Guid id, CancellationToken cancellationToken = default);

    Task MarkFailedAsync(Guid id, string error, CancellationToken cancellationToken = default);
}
