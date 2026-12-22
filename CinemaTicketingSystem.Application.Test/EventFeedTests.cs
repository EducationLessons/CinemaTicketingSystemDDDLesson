using CinemaTicketingSystem.Application.Contracts.Events;
using CinemaTicketingSystem.Application.Purchase.IntegrationEventHandlers;
using CinemaTicketingSystem.Application.Schedules.IntegrationEventHandlers;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds.DomainEvents;
using CinemaTicketingSystem.Infrastructure.Messaging.EventFeed;
using CinemaTicketingSystem.SharedKernel.ValueObjects;
using CinemaTicketingSystem.WebApi.Host.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaTicketingSystem.Application.Test;

/// <summary>The live feed of events the web app shows, and where its "who listens" answers come from.</summary>
public class EventFeedTests
{
    private static SeatHoldStartedEvent HoldStarted(int seat = 1)
    {
        return new SeatHoldStartedEvent(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 12, 25),
            new SeatPosition("A", seat));
    }

    private static InMemoryEventFeed NewFeed()
    {
        return new InMemoryEventFeed(new EventListenerCatalog());
    }

    [Fact]
    public void Record_KeepsTheLast200_OldestFirst()
    {
        InMemoryEventFeed feed = NewFeed();

        for (int i = 0; i < 205; i++) feed.RecordDomainEvent(HoldStarted(), typeof(SeatHold));

        IReadOnlyList<EventFeedEntry> recent = feed.Recent();
        Assert.Equal(200, recent.Count);
        Assert.Equal(6, recent[0].Sequence);
        Assert.Equal(205, recent[^1].Sequence);
    }

    [Fact]
    public void Record_FromManyThreads_KeepsLast200WithUniqueSequences()
    {
        InMemoryEventFeed feed = NewFeed();

        Parallel.For(0, 1000, _ => feed.RecordDomainEvent(HoldStarted(), typeof(SeatHold)));

        List<long> sequences = [.. feed.Recent().Select(entry => entry.Sequence)];
        Assert.Equal(200, sequences.Count);
        Assert.Equal(200, sequences.Distinct().Count());
        Assert.Equal(sequences.Order(), sequences);
        Assert.Equal(1000, sequences[^1]);
    }

    [Fact]
    public async Task Watch_AfterSequence_SkipsOlderEntries()
    {
        InMemoryEventFeed feed = NewFeed();
        for (int i = 1; i <= 3; i++) feed.RecordDomainEvent(HoldStarted(i), typeof(SeatHold));

        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        await using IAsyncEnumerator<EventFeedEntry> watch = feed.WatchAsync(2, timeout.Token).GetAsyncEnumerator();

        Assert.True(await watch.MoveNextAsync());
        Assert.Equal(3, watch.Current.Sequence);

        ValueTask<bool> next = watch.MoveNextAsync();
        feed.RecordDomainEvent(HoldStarted(4), typeof(SeatHold));
        Assert.True(await next);
        Assert.Equal(4, watch.Current.Sequence);
    }

    [Fact]
    public void RecordDomainEvent_FillsSourceAndPayload()
    {
        InMemoryEventFeed feed = NewFeed();

        feed.RecordDomainEvent(HoldStarted(), typeof(SeatHold));

        EventFeedEntry entry = Assert.Single(feed.Recent());
        Assert.Equal(EventKind.Domain, entry.Kind);
        Assert.Equal(EventStage.Raised, entry.Stage);
        Assert.Equal(nameof(SeatHoldStartedEvent), entry.EventName);
        Assert.Equal("SeatHold", entry.SourceAggregate);
        Assert.Equal("Ticketing", entry.SourceBoundedContext);
        Assert.Contains("\"seatPosition\"", entry.Payload);
        Assert.Empty(entry.Listeners);
    }

    [Theory]
    [InlineData(typeof(SeatHold), "Ticketing")]
    [InlineData(typeof(Movie), "Catalog")]
    [InlineData(typeof(TicketIssuanceCreatedIntegrationEventHandler), "Purchases")]
    [InlineData(typeof(MovieCreatedIntegrationEventHandler), "Scheduling")]
    [InlineData(typeof(string), null)]
    public void BoundedContextNames_Of(Type type, string? expected)
    {
        Assert.Equal(expected, BoundedContextNames.Of(type));
    }

    [Fact]
    public void Catalog_FromHostRegistration_ListsRealListeners()
    {
        ServiceCollection services = new();
        services.RegisterServiceBus(new ConfigurationBuilder().Build());

        EventListenerCatalog catalog = (EventListenerCatalog)services
            .Single(descriptor => descriptor.ServiceType == typeof(EventListenerCatalog)).ImplementationInstance!;

        Assert.Contains(new EventListenerInfo("MovieCreatedIntegrationEventHandler", "Scheduling"),
            catalog.For(EventKind.Integration, "MovieCreatedIntegrationEvent"));
        Assert.Contains(new EventListenerInfo("ShowMovieCreatedIntegrationEventHandler", "Ticketing"),
            catalog.For(EventKind.Integration, "MovieCreatedIntegrationEvent"));
        Assert.Contains(new EventListenerInfo("TicketIssuanceCreatedIntegrationEventHandler", "Purchases"),
            catalog.For(EventKind.Integration, "TicketIssuanceCreatedIntegrationEvent"));
        Assert.Contains(new EventListenerInfo("ReservationConfirmedEventHandler", "Ticketing"),
            catalog.For(EventKind.Domain, "ReservationConfirmedEvent"));
        Assert.Empty(catalog.For(EventKind.Domain, "SeatHoldStartedEvent"));
    }

    [Fact]
    public void Cursor_SameBoot_ResumesAfterItsSequence()
    {
        Assert.Equal(42, EventStreamCursor.ResumeAfter("b1:42", "b1", 0));
    }

    [Fact]
    public void Cursor_FromAnotherBoot_ReplaysTheWholeBacklog()
    {
        // The API restarted: its sequences began again at 1, so the old id means nothing here.
        Assert.Equal(0, EventStreamCursor.ResumeAfter("b0:150", "b1", 0));
        Assert.Equal(0, EventStreamCursor.ResumeAfter("150", "b1", 0));
    }

    [Fact]
    public void Cursor_WithoutLastEventId_UsesTheFallback()
    {
        Assert.Equal(7, EventStreamCursor.ResumeAfter(null, "b1", 7));
        Assert.Equal("b1:9", EventStreamCursor.Format("b1", 9));
    }

    [Fact]
    public void EachFeed_HasItsOwnBootId()
    {
        Assert.NotEqual(NewFeed().BootId, NewFeed().BootId);
    }
}
