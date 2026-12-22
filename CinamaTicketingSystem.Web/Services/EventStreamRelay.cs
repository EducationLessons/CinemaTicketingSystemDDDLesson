namespace CinemaTicketingSystem.Web.Services;

/// <summary>
///     Passes the API's live event stream (Server-Sent Events) through to the browser on the web app's own
///     address, so the page needs neither CORS nor the API's address.
/// </summary>
public static class EventStreamRelay
{
    public const string ClientName = "events";

    // Sent when the API cannot be reached: a 200 stream that only says "try again in 3 s". An error status would
    // make the browser's EventSource give up for good.
    private static readonly byte[] RetryLater = "retry: 3000\n\n"u8.ToArray();

    public static async Task RelayAsync(HttpContext context, IHttpClientFactory httpClientFactory,
        IHostApplicationLifetime lifetime, ILoggerFactory loggerFactory)
    {
        // The stream never ends by itself; it ends when the browser leaves or this app stops.
        using CancellationTokenSource stop =
            CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
        CancellationToken token = stop.Token;

        context.Response.ContentType = "text/event-stream";
        context.Response.Headers.CacheControl = "no-cache";

        using HttpRequestMessage request = new(HttpMethod.Get, "api/v1/events/stream");
        // A reconnecting EventSource sends the last id it saw; the API resumes after it.
        if (context.Request.Headers.TryGetValue("Last-Event-ID", out var lastEventId))
            request.Headers.TryAddWithoutValidation("Last-Event-ID", lastEventId.ToString());

        try
        {
            HttpClient client = httpClientFactory.CreateClient(ClientName);
            using HttpResponseMessage response =
                await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);

            if (!response.IsSuccessStatusCode)
            {
                await context.Response.Body.WriteAsync(RetryLater, token);
                return;
            }

            await using Stream upstream = await response.Content.ReadAsStreamAsync(token);
            byte[] buffer = new byte[8192];
            int read;
            while ((read = await upstream.ReadAsync(buffer, token)) > 0)
            {
                await context.Response.Body.WriteAsync(buffer.AsMemory(0, read), token);
                await context.Response.Body.FlushAsync(token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The browser left, or the app is stopping.
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            // The API is down or restarting; the browser reconnects after the retry delay.
            loggerFactory.CreateLogger(typeof(EventStreamRelay))
                .LogInformation("Event stream from the API ended: {Reason}", exception.Message);
            // Mid-stream the response just ends: the browser reconnects by itself. Writing more could cut an event.
            if (!context.Response.HasStarted)
                await context.Response.Body.WriteAsync(RetryLater, CancellationToken.None);
        }
    }
}
