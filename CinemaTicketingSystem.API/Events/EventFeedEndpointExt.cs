#region

using System.Net.ServerSentEvents;
using Asp.Versioning.Builder;
using CinemaTicketingSystem.Application.Contracts.Events;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Events;

/// <summary>
///     The live feed of every domain and integration event of the system, for the web app's teaching panel.
///     Anonymous on purpose: it is a teaching demo of the system's inner workings. Payloads carry ids
///     only (customer, issuance, reservation), no names, e-mails or card data.
/// </summary>
public static class EventFeedEndpointExt
{
    public static void AddEventFeedGroupEndpointExt(this WebApplication app, ApiVersionSet apiVersionSet)
    {
        RouteGroupBuilder group = app.MapGroup("api/v{version:apiVersion}/events").WithTags("events")
            .WithApiVersionSet(apiVersionSet).AllowAnonymous();

        group.MapGet("/", ([FromServices] IEventFeed feed) => TypedResults.Ok(feed.Recent()))
            .WithName("GetRecentEvents")
            .MapToApiVersion(1, 0);

        // A reconnecting EventSource sends the last id it saw; the feed resumes after it, so nothing repeats.
        group.MapGet("/stream", (HttpContext context, long? after, [FromServices] IEventFeed feed,
                [FromServices] IHostApplicationLifetime lifetime) =>
            {
                long resumeAfter = EventStreamCursor.ResumeAfter(context.Request.Headers["Last-Event-ID"],
                    feed.BootId, after ?? 0);

                // A stream never ends by itself; it must end when the API stops, or shutdown waits for it.
                CancellationTokenSource stop =
                    CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
                context.Response.RegisterForDispose(stop);

                return TypedResults.ServerSentEvents(StreamAsync(feed, resumeAfter, stop.Token));
            })
            .WithName("StreamEvents")
            .MapToApiVersion(1, 0);
    }

    private static async IAsyncEnumerable<SseItem<EventFeedEntry>> StreamAsync(IEventFeed feed, long after,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (EventFeedEntry entry in feed.WatchAsync(after, cancellationToken))
            yield return new SseItem<EventFeedEntry>(entry, "feed")
                { EventId = EventStreamCursor.Format(feed.BootId, entry.Sequence) };
    }
}
