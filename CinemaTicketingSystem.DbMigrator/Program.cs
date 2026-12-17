#region

using CinemaTicketingSystem.Infrastructure.DbMigrator;

#endregion

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

// Logs of the migration run show up in the Aspire dashboard when started by the AppHost.
builder.AddServiceDefaults();

builder.Services.AddHostedService<Migrator>();

IHost host = builder.Build();
host.Run();