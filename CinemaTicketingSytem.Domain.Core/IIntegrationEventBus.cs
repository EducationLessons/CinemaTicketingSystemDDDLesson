namespace CinemaTicketingSystem.SharedKernel;

/// <summary>Sends an already serialized integration event to the message broker.</summary>
public interface IIntegrationEventBus
{
    Task PublishAsync(string eventName, ReadOnlyMemory<byte> body, string messageId,
        CancellationToken cancellationToken = default);
}
