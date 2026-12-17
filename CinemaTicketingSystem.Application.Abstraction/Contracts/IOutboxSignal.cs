namespace CinemaTicketingSystem.Application.Contracts.Contracts;

/// <summary>
///     Wakes the outbox publisher as soon as a unit of work committed new outbox rows, so an integration event
///     does not wait for the next polling tick. Polling stays as the fallback (other instances, missed signals).
/// </summary>
public interface IOutboxSignal
{
    void Notify();

    /// <summary>Completes when <see cref="Notify" /> is called or the timeout elapses, whichever comes first.</summary>
    Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken);
}
