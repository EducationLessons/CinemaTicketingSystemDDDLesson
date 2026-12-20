// The whole system in one place: the infrastructure it needs and the order it starts in.
//   SQL Server ──► DbMigrator (applies EF Core migrations, then exits) ──► API
//   RabbitMQ ──────────────────────────────────────────────────────────► API ──► Web
var builder = DistributedApplication.CreateBuilder(args);

// Development keeps SQL Server and RabbitMQ, and their data, between runs. The end-to-end tests pass
// Containers:Persistent=false and get throw-away containers that never touch the development data.
bool persistentContainers = !string.Equals(builder.Configuration["Containers:Persistent"], "false",
    StringComparison.OrdinalIgnoreCase);

// One SQL Server for every bounded context; the contexts are separated by schema, not by database.
// The resource name of the database is also the connection string name the applications read:
// ConnectionStrings:CinemaTicketingDb.
var sqlServer = builder.AddSqlServer("sql");
if (persistentContainers) sqlServer.WithDataVolume().WithLifetime(ContainerLifetime.Persistent);

var database = sqlServer.AddDatabase("CinemaTicketingDb");

// The broker that carries the integration events between the bounded contexts.
var rabbitMq = builder.AddRabbitMQ("rabbitmq")
    .WithManagementPlugin();
if (persistentContainers) rabbitMq.WithDataVolume().WithLifetime(ContainerLifetime.Persistent);

var migrator = builder
    .AddDotnetProject("db-migrator",
        "../CinemaTicketingSystem.DbMigrator/CinemaTicketingSystem.Infrastructure.DbMigrator.csproj")
    .WithReference(database)
    .WaitFor(database);

var rabbitMqEndpoint = rabbitMq.GetEndpoint("tcp");

var api = builder.AddDotnetProject("api", "../CinemaTicketingSystem.Host/CinemaTicketingSystem.WebApi.Host.csproj")
    .WithReference(database)
    // The API reads the broker settings from its own "RabbitMq" options section, so they are handed over
    // under those names instead of as a connection string.
    .WithEnvironment("RabbitMq__HostName", rabbitMqEndpoint.Property(EndpointProperty.Host))
    .WithEnvironment("RabbitMq__Port", rabbitMqEndpoint.Property(EndpointProperty.Port))
    .WithEnvironment("RabbitMq__UserName", rabbitMq.Resource.UserNameReference)
    .WithEnvironment("RabbitMq__Password", rabbitMq.Resource.PasswordParameter)
    .WithHttpHealthCheck("/health")
    .WaitFor(rabbitMq)
    // The schema must be up to date before the first request and before the queue consumers start.
    .WaitForCompletion(migrator);

// The customer-facing web app. It calls the API by its resource name ("api"); service discovery supplies the address.
builder.AddDotnetProject("web", "../CinamaTicketingSystem.Web/CinamaTicketingSystem.Web.csproj")
    .WithReference(api)
    .WaitFor(api)
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

builder.Build().Run();
