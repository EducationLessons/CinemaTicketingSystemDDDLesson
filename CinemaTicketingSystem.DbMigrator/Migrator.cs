#region

using CinemaTicketingSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

#endregion

namespace CinemaTicketingSystem.Infrastructure.DbMigrator;

public class Migrator(
    ILogger<Migrator> logger,
    IConfiguration configuration,
    IHostApplicationLifetime hostApplicationLifetime) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Migrator running.");

        try
        {
            // Migration does not raise domain/integration events, so the context is built without the domain event dispatcher.
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(configuration.GetConnectionString("CinemaTicketingDb"))
                .Options;

            await using AppDbContext appDbContext = new(options, null);
            await appDbContext.Database.MigrateAsync(stoppingToken);

            logger.LogInformation("Migrator completed.");
        }
        finally
        {
            hostApplicationLifetime.StopApplication();
        }
    }
}
