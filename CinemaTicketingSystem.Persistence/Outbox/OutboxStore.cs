#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.SharedKernel;
using Microsoft.EntityFrameworkCore;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Outbox;

public class OutboxStore(AppDbContext context) : IOutboxStore
{
    public async Task<IReadOnlyList<OutboxEnvelope>> GetPendingAsync(int batchSize,
        CancellationToken cancellationToken = default)
    {
        return await context.OutboxMessages
            .AsNoTracking()
            // No attempt limit: publishing only fails when the broker is unreachable, and an outage of any
            // length must delay the events, not lose them. Attempts is kept for diagnostics.
            .Where(x => x.ProcessedOnUtc == null)
            .OrderBy(x => x.OccurredOnUtc)
            .Take(batchSize)
            .Select(x => new OutboxEnvelope(x.Id, x.EventName, x.Payload, x.Attempts))
            .ToListAsync(cancellationToken);
    }

    public Task MarkPublishedAsync(Guid id, CancellationToken cancellationToken = default)
    {
        DateTime now = DomainClock.UtcNow;

        return context.OutboxMessages
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.ProcessedOnUtc, now)
                .SetProperty(x => x.Attempts, x => x.Attempts + 1)
                .SetProperty(x => x.LastError, (string?)null), cancellationToken);
    }

    public Task MarkFailedAsync(Guid id, string error, CancellationToken cancellationToken = default)
    {
        string lastError = error.Length > 2000 ? error[..2000] : error;

        return context.OutboxMessages
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Attempts, x => x.Attempts + 1)
                .SetProperty(x => x.LastError, lastError), cancellationToken);
    }
}
