using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.Events;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Application.Test.core;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Infrastructure.Persistence;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CinemaTicketingSystem.Application.Test;

/// <summary>What a customer's booking writes into the live event feed, as it happens.</summary>
[Collection(IntegrationTestCollection.Name)]
public class EventCaptureTests(IntegrationTestWebAppFactory factory)
{
    private readonly Guid _customerId = Guid.NewGuid();
    private static DateOnly Tomorrow => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

    /// <summary>A host of the API whose signed-in user is this test's customer; it has its own event feed.</summary>
    private WebApplicationFactory<Program> CustomerApp()
    {
        return factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUserContext>();
            services.AddScoped<IUserContext>(_ => new FakeUserContext(_customerId));
        }));
    }

    private IServiceScope ScopeAsCustomer()
    {
        return CustomerApp().Services.CreateScope();
    }

    private static async Task<ScheduledMovieShow> AddShowAsync(AppDbContext db)
    {
        Guid movieId = Guid.NewGuid();
        ScheduledMovieShow show = new(Guid.NewGuid(), movieId, Guid.NewGuid(), new TimeOnly(20, 0),
            new TimeOnly(22, 0), new Price(150m, "TRY"), SeatLayout.FromCodes(["A:1", "A:2"]), Tomorrow,
            Tomorrow.AddDays(10));
        db.ScheduledMovieShows.Add(show);
        db.ShowMovies.Add(new ShowMovie(movieId, "Feed"));
        await db.SaveChangesAsync();
        return show;
    }

    private static async Task HoldA1Async(IServiceProvider services, Guid showId)
    {
        AppResult held = await services.GetRequiredService<ISeatHoldAppService>()
            .CreateAsync(new CreateSeatHoldRequest([new SeatPositionDto("A", 1)], showId, Tomorrow));
        Assert.True(held.IsSuccess);
    }

    private List<EventFeedEntry> MyEntries(IServiceProvider services, string eventName)
    {
        string customer = _customerId.ToString();
        return [.. services.GetRequiredService<IEventFeed>().Recent()
            .Where(entry => entry.EventName == eventName && entry.Payload.Contains(customer))];
    }

    [Fact]
    public async Task HoldingASeat_RecordsSeatHoldStartedEvent_WithNoListener()
    {
        using IServiceScope scope = ScopeAsCustomer();
        ScheduledMovieShow show = await AddShowAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());

        await HoldA1Async(scope.ServiceProvider, show.Id);

        EventFeedEntry entry = Assert.Single(MyEntries(scope.ServiceProvider, "SeatHoldStartedEvent"));
        Assert.Equal(EventKind.Domain, entry.Kind);
        Assert.Equal("SeatHold", entry.SourceAggregate);
        Assert.Equal("Ticketing", entry.SourceBoundedContext);
        Assert.Empty(entry.Listeners);
    }

    [Fact]
    public async Task IssuingTickets_StoresTicketIssuanceCreatedInOutbox_WithPurchasesListener()
    {
        using IServiceScope scope = ScopeAsCustomer();
        IServiceProvider services = scope.ServiceProvider;
        ScheduledMovieShow show = await AddShowAsync(services.GetRequiredService<AppDbContext>());

        await HoldA1Async(services, show.Id);
        Assert.True((await services.GetRequiredService<ISeatHoldAppService>()
            .ConfirmAsync(new ConfirmSeatHoldRequest(show.Id, Tomorrow))).IsSuccess);
        Assert.True((await services.GetRequiredService<ITicketIssuanceAppService>()
            .Create(new CreateTicketIssuanceRequest(show.Id, Tomorrow))).IsSuccess);

        EventFeedEntry entry = Assert.Single(MyEntries(services, "TicketIssuanceCreatedIntegrationEvent"));
        Assert.Equal(EventKind.Integration, entry.Kind);
        Assert.Equal(EventStage.StoredInOutbox, entry.Stage);
        Assert.Equal("TicketIssuance", entry.SourceAggregate);
        Assert.NotNull(entry.CorrelationId);
        Assert.Contains(new EventListenerInfo("TicketIssuanceCreatedIntegrationEventHandler", "Purchases"),
            entry.Listeners);
    }

    [Fact]
    public async Task Stream_ResumesAfterLastEventId()
    {
        WebApplicationFactory<Program> app = CustomerApp();
        using IServiceScope scope = app.Services.CreateScope();
        ScheduledMovieShow show = await AddShowAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        await HoldA1Async(scope.ServiceProvider, show.Id);
        IEventFeed feed = scope.ServiceProvider.GetRequiredService<IEventFeed>();
        long last = feed.Recent()[^1].Sequence;

        using HttpClient client = app.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/v1/events/stream");
        request.Headers.Add("Last-Event-ID", EventStreamCursor.Format(feed.BootId, last - 1));
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        using HttpResponseMessage response =
            await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        using StreamReader reader = new(await response.Content.ReadAsStreamAsync(timeout.Token));
        List<string> lines = [];
        while (lines.Count < 3) lines.Add((await reader.ReadLineAsync(timeout.Token))!);

        Assert.Equal("event: feed", lines[0]);
        Assert.Contains("\"sequence\":" + last, lines[1]);
        Assert.Equal("id: " + EventStreamCursor.Format(feed.BootId, last), lines[2]);
    }

    [Fact]
    public async Task SaveThatFails_RecordsNothing()
    {
        using IServiceScope scope = ScopeAsCustomer();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ScheduledMovieShow show = await AddShowAsync(db);
        db.SeatHolds.Add(new SeatHold(show.Id, _customerId, new SeatPosition("A", 2), Tomorrow));
        await db.SaveChangesAsync();

        // A second hold on the same seat breaks the unique index: the save rolls back, so its event never happened.
        db.SeatHolds.Add(new SeatHold(show.Id, _customerId, new SeatPosition("A", 2), Tomorrow));
        await Assert.ThrowsAnyAsync<Exception>(() => db.SaveChangesAsync());

        Assert.Single(MyEntries(scope.ServiceProvider, "SeatHoldStartedEvent"));
    }
}
