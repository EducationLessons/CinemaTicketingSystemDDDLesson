#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.Repositories;
using Microsoft.Data.SqlClient;
using CinemaTicketingSystem.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence;

public class UnitOfWork(AppDbContext context, IOutboxSignal outboxSignal) : IUnitOfWork
{
    // SQL Server: 2601 = duplicate key in a unique index, 2627 = unique/primary key constraint violation.
    private const int DuplicateKeyInUniqueIndex = 2601;
    private const int UniqueConstraintViolation = 2627;

    public Task<int> SaveChangesAsync()
    {
        return SaveChangesAsync(CancellationToken.None);
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            int affected = await context.SaveChangesAsync(cancellationToken);

            // Domain event handlers add outbox rows while the save is running; once they are committed
            // the publisher is woken up instead of waiting for its next polling tick.
            if (context.ChangeTracker.Entries<OutboxMessage>().Any())
            {
                foreach (EntityEntry<OutboxMessage> entry in context.ChangeTracker.Entries<OutboxMessage>().ToList())
                    entry.State = EntityState.Detached;

                outboxSignal.Notify();
            }

            return affected;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException
                                                  {
                                                      Number: DuplicateKeyInUniqueIndex or UniqueConstraintViolation
                                                  })
        {
            throw new UniqueConstraintViolationException(exception);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConcurrencyConflictException(exception);
        }
    }
}
