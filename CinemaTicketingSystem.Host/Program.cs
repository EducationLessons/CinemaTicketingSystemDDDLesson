#region

using CinemaTicketingSystem.Application;
using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Domain;
using CinemaTicketingSystem.Infrastructure.Authentication;
using CinemaTicketingSystem.Presentation.API;
using CinemaTicketingSystem.Presentation.API.Account;
using CinemaTicketingSystem.Presentation.API.Catalog;
using CinemaTicketingSystem.Presentation.API.Events;
using CinemaTicketingSystem.Presentation.API.Extensions;
using CinemaTicketingSystem.Presentation.API.Purchase;
using CinemaTicketingSystem.Presentation.API.Schedule;
using CinemaTicketingSystem.Presentation.API.Ticketing;
using CinemaTicketingSystem.WebApi.Host.BackgroundServices;
using CinemaTicketingSystem.WebApi.Host.Extensions;
using CinemaTicketingSystem.WebApi.Host.Identities;
using FluentValidation;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;

#endregion

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// OpenTelemetry (logs, traces, metrics), health checks and service discovery; exported to the Aspire
// dashboard when the application is started by the AppHost, a no-op exporter otherwise.
builder.AddServiceDefaults();


builder.Services.AddOpenApi();


builder.Services.RegisterLocalization();
builder.Services.RegisterCaching();
builder.Services.AddOptions(builder.Configuration);
builder.Services.RegisterServiceBus(builder.Configuration);
builder.Services.RegisterDomainServices(typeof(DomainAssembly).Assembly);
builder.Services.RegisterPersistence(builder.Configuration);
builder.Services.RegisterConventions(typeof(ApplicationAssembly).Assembly,
    typeof(ApplicationAbstractionAssembly).Assembly, typeof(IdentityAssembly).Assembly, typeof(ApiAssembly).Assembly);




builder.Services.AddValidatorsFromAssembly(typeof(ApiAssembly).Assembly);
builder.Services.AddScoped<AppDependencyService>();
builder.Services.AddVersioningExt();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BusinessExceptionHandler>().AddExceptionHandler<UserFriendlyExceptionHandler>()
    .AddExceptionHandler<BadRequestExceptionHandler>()
    .AddExceptionHandler<ConflictExceptionHandler>()
    .AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.RegisterIdentity(builder.Configuration);
builder.Services.AddHostedService<TicketingMaintenanceHostedService>();
WebApplication app = builder.Build();

// Localization runs before the exception handler, so handlers localize error messages in the request's culture.
IOptions<RequestLocalizationOptions> locOptions = app.Services.GetRequiredService<IOptions<RequestLocalizationOptions>>();
app.UseRequestLocalization(locOptions.Value);
app.UseExceptionHandler();

// /health and /alive (Development only); the AppHost waits for /health before it reports the API as ready.
app.MapDefaultEndpoints();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}


app.AddCatalogGroupEndpointExt(app.AddVersionSetExt());
app.AddScheduleGroupEndpointExt(app.AddVersionSetExt());
app.AddAccountGroupEndpointExt(app.AddVersionSetExt());
app.AddTicketingGroupEndpointExt(app.AddVersionSetExt());
app.AddPurchaseGroupEndpointExt(app.AddVersionSetExt());
app.AddEventFeedGroupEndpointExt(app.AddVersionSetExt());

app.UseAuthentication();
app.UseAuthorization();
app.Run();

public partial class Program
{
}