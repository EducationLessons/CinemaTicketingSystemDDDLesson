#region

using CinemaTicketingSystem.Application.Contracts.Contracts;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

public sealed class OutboxSignal : IOutboxSignal, IDisposable
{
    // Capacity 1: several notifications before the publisher wakes up collapse into one wake-up.
    private readonly SemaphoreSlim _semaphore = new(0, 1);

    public void Notify()
    {
        try
        {
            _semaphore.Release();
        }
        catch (SemaphoreFullException)
        {
            // A wake-up is already pending.
        }
    }

    public Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        return _semaphore.WaitAsync(timeout, cancellationToken);
    }

    public void Dispose()
    {
        _semaphore.Dispose();
    }
}
