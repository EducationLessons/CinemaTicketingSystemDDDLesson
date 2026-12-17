#region

using CinemaTicketingSystem.Infrastructure.DbMigrator;

#endregion

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHostedService<Migrator>();

IHost host = builder.Build();
host.Run();