# Seat Hold Countdown and Live Event Feed Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the seat hold and its countdown visible in the web UI. Show every domain and integration event live
in a side panel, with its payload, the aggregate and bounded context that raised it, and its listeners.

**Architecture:** A singleton `InMemoryEventFeed` keeps the last 200 entries. Four capture points write to it:
- `DomainEventsInterceptor`;
- `IntegrationEventsToOutboxInterceptor`;
- `OutboxPublisherHostedService`;
- `RabbitMqConsumerHostedService`.

Listeners come from an `EventListenerCatalog`, filled while handlers are registered. The API streams the feed over
SSE, and the web app relays the stream on its own origin. `Shows/Detail` is split into separate hold, confirm,
cancel, buy and reserve steps. It reads the customer's live holds from a new API endpoint for the countdown.

**Tech Stack:** .NET 11, ASP.NET Core minimal APIs (`TypedResults.ServerSentEvents`), Razor Pages, vanilla JS
`EventSource`, xUnit, Playwright, Aspire testing.

**Spec:** `docs/superpowers/specs/2026-12-22-seat-hold-countdown-and-event-feed-design.md`

## Global Constraints

- No new NuGet packages, in the API or in the web app.
- Do not commit. The user commits when they ask ("commit yap"). Leave changes in the working tree.
- Hold rules stay as they are: `SeatHold.PendingHoldMinutes = 5`, `SeatHold.ConfirmedHoldMinutes = 5`.
- The feed keeps the last 200 entries, all events of the system, with no per-user filter.
- Listeners come only from registrations: the DI domain-event handlers and the `AddIntegrationEventHandler`
  subscriptions. There is no hand-written list.
- An event with no listener shows the exact text `Dinleyen yok`.
- UI copy is Turkish. The project is desktop only: no mobile layout work.
- Web project folder and file names keep the existing "Cinama" spelling.

## Review Focus

1. **Countdown hits zero on the page.** The page reloads. The hold is gone (GET returns no live hold) and the seats
   can be selected again. Task 3 pins it with `GetMine_SkipsExpiredHolds`.
2. **SSE reconnect.** The browser `EventSource` reconnects with `Last-Event-ID`. It must not get duplicates. Task 1
   pins it with `Watch_AfterSequence_SkipsOlderEntries`. Task 3 makes the endpoint read `Last-Event-ID`.
3. **Concurrent writers.** Request threads and the consumer record at the same time. Task 1 pins it with
   `Record_FromManyThreads_KeepsLast200WithUniqueSequences`.
4. **Reload while a hold is live.** The countdown continues from the server's remaining time; it does not restart at
   5:00. Task 4 pins it with `Reload_KeepsTheCountdownRunning`.
5. **Relay outlives the HTTP resilience timeout.** The standard handler's 30 s total timeout must not close the
   stream. Task 4 pins it with `EventStream_StaysOpenPast30Seconds`.

---

### Task 1: Event feed, listener catalog, bounded-context names

**Files:**
- Create: `CinemaTicketingSystem.Application.Abstraction/Events/EventFeedEntry.cs` (namespace
  `CinemaTicketingSystem.Application.Contracts.Events`). It holds the types below and `IEventFeed`.
- Create: `CinemaTicketingSystem.ServiceBus/EventFeed/InMemoryEventFeed.cs`
- Create: `CinemaTicketingSystem.ServiceBus/EventFeed/EventListenerCatalog.cs`
- Create: `CinemaTicketingSystem.ServiceBus/EventFeed/BoundedContextNames.cs`
- Modify: `CinemaTicketingSystem.ServiceBus/MessagingServiceCollectionExtensions.cs`. Both `AddIntegrationEventHandler`
  and `AddDomainEventDispatching` add listeners to the catalog. `AddRabbitMqMessaging` registers the feed.
- Test: `CinemaTicketingSystem.Application.Test/EventFeedTests.cs`

**Interfaces:**
- Produces:
  ```csharp
  public enum EventKind { Domain, Integration }
  public enum EventStage { Raised, StoredInOutbox, Published, Handled }
  public sealed record EventListenerInfo(string Handler, string BoundedContext);
  public sealed record EventFeedEntry(long Sequence, DateTime OccurredAtUtc, EventKind Kind, EventStage Stage,
      string EventName, string? SourceBoundedContext, string? SourceAggregate, string Payload,
      IReadOnlyList<EventListenerInfo> Listeners, Guid? CorrelationId, string? HandledBy);
  public interface IEventFeed
  {
      void RecordDomainEvent(object domainEvent, Type sourceAggregate);
      void RecordIntegrationEvent(EventStage stage, string eventName, string payload, Guid correlationId,
          Type? sourceAggregate = null, string? handledBy = null);
      IReadOnlyList<EventFeedEntry> Recent();                      // oldest first
      IAsyncEnumerable<EventFeedEntry> WatchAsync(long afterSequence, CancellationToken cancellationToken);
  }
  public sealed class EventListenerCatalog
  {
      public void Add(EventKind kind, Type eventType, Type handlerType);
      public IReadOnlyList<EventListenerInfo> For(EventKind kind, string eventName);
  }
  public static class BoundedContextNames { public static string? Of(Type type); }
  ```
- `InMemoryEventFeed(EventListenerCatalog catalog)` is a singleton, registered as `IEventFeed`. The catalog is one
  instance, added as a singleton. Get it with a `GetOrAddCatalog(IServiceCollection)` helper, so that every
  registration call shares it.

- [ ] **Step 1: Write the failing tests** in `EventFeedTests`:
  - `Record_KeepsTheLast200_OldestFirst`: record 205 domain events. `Recent().Count == 200`, and
    `Recent()[0].Sequence == 6`.
  - `Record_FromManyThreads_KeepsLast200WithUniqueSequences`: run `Parallel.For(0, 1000, …)`. Then
    `Recent().Count == 200`, `Recent().Select(e => e.Sequence).Distinct().Count() == 200`, and the sequences
    increase.
  - `Watch_AfterSequence_SkipsOlderEntries`: record 3 events, then `WatchAsync(2, ct)`. The first item has
    `Sequence == 3`. The next item is one recorded after `WatchAsync` started.
  - `RecordDomainEvent_FillsSourceAndPayload`: record a `SeatHoldStartedEvent` with `typeof(SeatHold)`.
    `Kind == Domain`, `Stage == Raised`, `SourceAggregate == "SeatHold"`, `SourceBoundedContext == "Ticketing"`.
    `Payload` contains `"seatPosition"`.
  - `BoundedContextNames_Of`: check these pairs:

    | Type | Expected |
    |---|---|
    | `typeof(SeatHold)` | `"Ticketing"` |
    | `typeof(Movie)` | `"Catalog"` |
    | `typeof(TicketIssuanceCreatedIntegrationEventHandler)` (Application.Purchase) | `"Purchases"` |
    | `typeof(MovieCreatedIntegrationEventHandler)` (Application.Schedules) | `"Scheduling"` |
    | `typeof(string)` | `null` |

  - `Catalog_FromHostRegistration_ListsRealListeners`: call `services.RegisterServiceBus(new ConfigurationBuilder().Build())`,
    then resolve the catalog from the descriptors. Assert:
    - `For(Integration, "MovieCreatedIntegrationEvent")` contains
      `("MovieCreatedIntegrationEventHandler", "Scheduling")` and
      `("ShowMovieCreatedIntegrationEventHandler", "Ticketing")`.
    - `For(Integration, "TicketIssuanceCreatedIntegrationEvent")` contains
      `("TicketIssuanceCreatedIntegrationEventHandler", "Purchases")`.
    - `For(Domain, "ReservationConfirmedEvent")` contains `("ReservationConfirmedEventHandler", "Ticketing")`.
    - `For(Domain, "SeatHoldStartedEvent")` is empty.
- [ ] **Step 2: Run the tests and see them fail.** Run: `dotnet test CinemaTicketingSystem.Application.Test --filter "FullyQualifiedName~EventFeedTests"`.
  Expected: compile errors for the missing types.
- [ ] **Step 3: Implement the types.**
  - The feed uses a lock around a `Queue<EventFeedEntry>` and a `long` counter. It has one unbounded `Channel` per
    watcher; a watcher's channel is removed when its token cancels.
  - Serialize payloads with `JsonSerializerDefaults.Web`.
  - `BoundedContextNames.Of` matches `.BoundedContexts.{X}.`, or `CinemaTicketingSystem.Application.{X}.`. It maps
    `Purchase` to `Purchases`, `Schedules` to `Scheduling`, and `Catalog`, `Ticketing`, `Account(s)` to themselves.
  - Integration subscriptions register under `EventKind.Integration` with `typeof(TEvent).Name`. Domain handlers
    register under the generic argument of their `IDomainEventHandler<>`.
- [ ] **Step 4: Run the tests and see them pass.** Run the same command. Expected: 6 passed.

### Task 2: Capture events at the four points

**Files:**
- Modify: `CinemaTicketingSystem.Persistence/AppDbContext.cs`. Add the constructor parameter
  `IEventFeed? eventFeed = null` and pass it to both interceptors.
- Modify: `CinemaTicketingSystem.Persistence/Interceptors/DomainEventsInterceptor.cs`. `TakeDomainEvents` returns
  `List<(IAggregateRoot Source, IDomainEvent Event)>`. Call `eventFeed?.RecordDomainEvent(event, source.GetType())`
  right before `PublishAsync`.
- Modify: `CinemaTicketingSystem.Persistence/Interceptors/IntegrationEventsToOutboxInterceptor.cs`. Change the
  constructor to `(IEventFeed? eventFeed)`. After each `OutboxMessage` is created, call
  `RecordIntegrationEvent(StoredInOutbox, message.EventName, payload, message.Id, aggregate.GetType())`.
- Modify: `CinemaTicketingSystem.ServiceBus/OutboxPublisherHostedService.cs`. Inject `IEventFeed`. After
  `MarkPublishedAsync`, call `RecordIntegrationEvent(Published, message.EventName, message.Payload, message.Id)`.
- Modify: `CinemaTicketingSystem.ServiceBus/RabbitMqConsumerHostedService.cs`. Inject `IEventFeed`. After the ack,
  call `RecordIntegrationEvent(Handled, eventName, Encoding.UTF8.GetString(eventArgs.Body.Span), Guid.Parse(messageId!), handledBy: handlerName)`.
  Skip the call when `messageId` is not a GUID.
- Test: `CinemaTicketingSystem.Application.Test/EventCaptureTests.cs`, in `[Collection(IntegrationTestCollection.Name)]`.
  Use the `ScopeAsCustomer` pattern from `CustomerFlowServicesTests`.

**Interfaces:**
- Consumes: `IEventFeed`, `EventStage` from Task 1.
- Produces: feed entries with `CorrelationId` = outbox id. The id is the same for all three stages of one
  integration event. Task 5 groups cards by it.

- [ ] **Step 1: Write the failing tests:**
  - `HoldingASeat_RecordsSeatHoldStartedEvent_WithNoListener`: add a show (the `AddShowAsync` pattern), then call
    `ISeatHoldAppService.CreateAsync` for A:1 today. The feed's last `SeatHoldStartedEvent` entry has
    `SourceAggregate == "SeatHold"` and `Listeners` empty.
  - `IssuingTickets_StoresTicketIssuanceCreatedInOutbox_WithPurchasesListener`: hold, confirm and
    `ITicketIssuanceAppService.Create`. The feed has a `TicketIssuanceCreatedIntegrationEvent` entry with
    `Stage == StoredInOutbox`, `SourceAggregate == "TicketIssuance"`, a non-null `CorrelationId`, and a listener
    `("TicketIssuanceCreatedIntegrationEventHandler", "Purchases")`.
- [ ] **Step 2: Run the tests and see them fail.** Run: `dotnet test CinemaTicketingSystem.Application.Test --filter "FullyQualifiedName~EventCaptureTests"`.
  Expected: FAIL, because no entries are recorded.
- [ ] **Step 3: Implement the changes in the files listed above.**
- [ ] **Step 4: Run the tests and see them pass.** Then run the whole `CinemaTicketingSystem.Application.Test`
  project. Expected: all tests pass (26 existing + 8 new).

### Task 3: API endpoints for the event stream and my holds

**Files:**
- Create: `CinemaTicketingSystem.API/Events/EventFeedEndpointExt.cs`. It has the extension
  `AddEventFeedGroupEndpointExt(this WebApplication app, ApiVersionSet set)`, with group
  `api/v{version:apiVersion}/events`, tag `events`, and `AllowAnonymous`:
  - `GET /` returns `Ok(feed.Recent())`.
  - `GET /stream` returns
    `TypedResults.ServerSentEvents(feed.WatchAsync(after, ct).Select(e => new SseItem<EventFeedEntry>(e, "feed") { EventId = e.Sequence.ToString() }))`.
    `after` is the `Last-Event-ID` header, else the `after` query value, else `0`.
- Modify: `CinemaTicketingSystem.Host/Program.cs`. Add `app.AddEventFeedGroupEndpointExt(app.AddVersionSetExt());`.
- Create: `CinemaTicketingSystem.Application.Abstraction/Ticketing/MySeatHoldDto.cs` with
  `public record MySeatHoldDto(string Row, int Number, string Status, int SecondsLeft);`
- Modify: `ISeatHoldAppService` and `SeatHoldAppService`. Add
  `Task<AppResult<List<MySeatHoldDto>>> GetMineAsync(Guid scheduledMovieShowId, DateOnly screeningDate)`. It returns
  only non-expired holds of the signed-in customer, ordered by Row, then Number. `Status` is `"Pending"` or
  `"Confirmed"`. `SecondsLeft = (int)Math.Ceiling((ExpiresAt - DomainClock.UtcNow).TotalSeconds)`.
- Create: `CinemaTicketingSystem.API/Ticketing/SeatHold/GetMine/GetMySeatHoldsEndpoint.cs` with
  `GET /seatholds/mine?scheduledMovieShowId=&screeningDate=`. Chain it in `TicketingEndpointExt`, which is
  authorized.
- Test: add to `CinemaTicketingSystem.Application.Test/CustomerFlowServicesTests.cs`.

**Interfaces:**
- Produces:
  - HTTP `GET api/v1/events/stream`: SSE event type `feed`, data is `EventFeedEntry` JSON in camelCase, id is the
    sequence.
  - HTTP `GET api/v1/ticketing/seatholds/mine`: returns `MySeatHoldDto[]` in the usual `AppResult` envelope.

- [ ] **Step 1: Write the failing tests:**
  - `GetMine_ReturnsLiveHoldsWithSecondsLeft`: hold A:1 and A:2. Result `[("A",1,"Pending",s),("A",2,"Pending",s)]`
    with `0 < s <= 300`. After confirm, `Status == "Confirmed"` and `SecondsLeft <= 300`.
  - `GetMine_SkipsExpiredHolds`: hold A:1, then move `DomainClock.Use(…)` 6 minutes ahead. The result is empty.
    Call `DomainClock.Reset()` in `finally`.
- [ ] **Step 2: Run the tests and see them fail.** Run: `dotnet test CinemaTicketingSystem.Application.Test --filter "FullyQualifiedName~GetMine"`.
  Expected: compile error.
- [ ] **Step 3: Implement the service method and both endpoints.**
- [ ] **Step 4: Run the tests and see them pass.** Then smoke-test the stream with the AppHost running:
  `curl -N http://<api>/api/v1/events/stream`. It prints `event: feed` lines when a seat is held in the browser.

### Task 4: Web hold flow with countdown, and the stream relay

**Files:**
- Modify: `CinamaTicketingSystem.Web/Services/ApiModels.cs`. Add `MySeatHold(string Row, int Number, string Status, int SecondsLeft)`.
- Modify: `CinamaTicketingSystem.Web/Services/CinemaApiClient.cs`. Add `Task<ApiResult<List<MySeatHold>>> GetMySeatHoldsAsync(Guid showId, DateOnly date)`.
- Modify: `CinamaTicketingSystem.Web/Program.cs`:
  - Add a named client `"events"` with base address `https+http://api` and `.RemoveAllResilienceHandlers()`. Check
    the API with Context7 or Microsoft Learn before writing it.
  - Map `GET /events/stream`. It forwards `Last-Event-ID`, uses `HttpCompletionOption.ResponseHeadersRead`, sets
    `text/event-stream`, and copies the body with a flush after each read.
- Modify: `CinamaTicketingSystem.Web/Pages/Shows/Detail.cshtml.cs`:
  - Replace `TakeSeatsAsync` with these handlers, each redirecting back to the page unless stated:
    - `OnPostHoldAsync`: cancel previous holds, then hold the picked seats.
    - `OnPostConfirmAsync`.
    - `OnPostCancelAsync`.
    - `OnPostBuyAsync`: issue tickets, then redirect to Checkout.
    - `OnPostReserveAsync`: reserve and confirm, then redirect to My/Reservations.
  - On GET for a signed-in user, load `Holds`. Derive these properties:
    - `HoldState`: `None`, `Pending` or `Confirmed`. Use `Confirmed` only when all holds are confirmed.
    - `SecondsLeft`: the minimum over the holds.
    - `HeldSeatCodes`.
- Modify: `CinamaTicketingSystem.Web/Pages/Shows/Detail.cshtml`. The summary panel by state:
  - `None`: seat checkboxes and `hold-button` "Koltukları tut".
  - `Pending`: held seats, `hold-countdown`, `confirm-button` "Onayla", `cancel-hold-button` "Vazgeç".
  - `Confirmed`: the countdown, `buy-button` "Satın al", `reserve-button` "Rezerve et, sonra öde", and
    `cancel-hold-button`.
  - The status label `data-testid="hold-status"` reads "Tutuldu · onay bekliyor" or "Onaylandı".
  - The customer's own held seats get the class `held-mine`.
- Modify: `CinamaTicketingSystem.Web/wwwroot/js/site.js`. `[data-countdown]` reads `data-seconds-left`, shows `mm:ss`
  every second, and at 0 calls `location.reload()`.
- Modify: `CinemaTicketingSystem.E2E.Tests/BrowserTest.cs`. Add `HoldAndConfirmAsync(IPage page)`: click hold, wait
  for `hold-status` to say "onay bekliyor", click confirm, wait for "Onaylandı". Call it before every `buy-button`
  and `reserve-button` click in `BrowserTest`, `PurchaseTests:111` and `ReservationTests:17,52`. In
  `BrowsingTests:44-48`, the button that is disabled until a seat is picked is now `hold-button`.
- Test: `CinemaTicketingSystem.E2E.Tests/HoldFlowTests.cs`

**Interfaces:**
- Consumes: `GET api/v1/ticketing/seatholds/mine` and `GET api/v1/events/stream` from Task 3.
- Produces: web route `GET /events/stream`, which Task 5's JS uses. Test ids `hold-button`, `confirm-button`,
  `cancel-hold-button`, `hold-status`, `hold-countdown`.

- [ ] **Step 1: Write the failing E2E tests:**
  - `Hold_StartsCountdown_ThenConfirmEnablesBuy`: pick A1 and hold. `hold-countdown` matches `^0[45]:\d\d$`.
    `confirm-button` is visible and `buy-button` is not. After confirm, `buy-button` is visible.
  - `Reload_KeepsTheCountdownRunning`: hold, wait 3 s, reload. The countdown is ≤ `04:58`.
  - `CancelHold_FreesTheSeats`: hold A1, then cancel. `seat-A1` is enabled again and `hold-button` is visible.
  - `EventStream_StaysOpenPast30Seconds`: open `/events/stream` in the page context with `fetch` and a reader. Wait
    35 s, hold a seat, and expect a chunk containing `SeatHoldStartedEvent`.
- [ ] **Step 2: Run the tests and see them fail.** Run: `dotnet test CinemaTicketingSystem.E2E.Tests --filter "FullyQualifiedName~HoldFlowTests"`.
  Expected: FAIL, locator `hold-button` not found.
- [ ] **Step 3: Implement the web changes listed above.**
- [ ] **Step 4: Run the whole E2E suite and see it pass.** Run: `dotnet test CinemaTicketingSystem.E2E.Tests`.
  Expected: 13 existing + 4 new pass.

### Task 5: Event panel

**Files:**
- Modify: `CinamaTicketingSystem.Web/Pages/Shared/_Layout.cshtml`:
  - The panel is open by default on every page; a closed state is remembered in `localStorage["eventFeedOpen"]`.
  - A toggle button `data-testid="event-feed-toggle"` "Olaylar" with a counter badge.
  - `<aside class="event-feed" data-testid="event-feed">` holding a list.
  - The script `~/js/event-feed.js`.
- Create: `CinamaTicketingSystem.Web/wwwroot/js/event-feed.js`:
  - `new EventSource("/events/stream")`, listening to `"feed"`. Newest card first, at most 200 cards.
  - Domain entries get one card each.
  - Integration entries are grouped by `correlationId` into one card. Its stage list ticks "Outbox'a yazıldı",
    "RabbitMQ'ya gönderildi" and "İşlendi: {handledBy}".
  - The card header shows the event name and a kind badge ("Domain" / "Integration").
  - The card shows the source line "{sourceBoundedContext} · {sourceAggregate}" and the payload in `<details><pre>`.
  - The card lists the listeners `data-testid="event-listener"` as "{handler} ({boundedContext})", or
    `Dinleyen yok`.
  - The card carries `data-testid="event-card"` and `data-event-name="{eventName}"`.
- Modify: `CinamaTicketingSystem.Web/wwwroot/css/site.css`. A fixed right panel, about 380 px wide, scrollable.
  Kind badges use two distinct colors. Follow the existing variables.
- Modify: `docs/events.md`. Add a short section "Olayları canlı izlemek" that points to the panel and the
  `api/v1/events` endpoints.
- Test: `CinemaTicketingSystem.E2E.Tests/EventFeedTests.cs`

**Interfaces:**
- Consumes: web `GET /events/stream` from Task 4, and the `EventFeedEntry` JSON shape (camelCase) from Task 1.

- [ ] **Step 1: Write the failing E2E tests:**
  - `Panel_IsOpenByDefault`: on `/`, `event-feed` is visible without a click.
  - `HoldingASeat_ShowsSeatHoldStartedEvent_WithNoListener`: hold A1. A card
    `[data-event-name='SeatHoldStartedEvent']` appears. It contains `Ticketing · SeatHold` and `Dinleyen yok`, and
    its payload contains `"row":"A"`.
  - `BuyingTickets_ShowsIntegrationEventReachingPurchases`: hold, confirm and buy. The card
    `[data-event-name='TicketIssuanceCreatedIntegrationEvent']` has the listener
    `TicketIssuanceCreatedIntegrationEventHandler (Purchases)`. Within 15 s it shows the stage
    `İşlendi: TicketIssuanceCreatedIntegrationEventHandler`.
- [ ] **Step 2: Run the tests and see them fail.** Run: `dotnet test CinemaTicketingSystem.E2E.Tests --filter "FullyQualifiedName~EventFeedTests"`.
  Expected: FAIL, locator `event-feed` not found.
- [ ] **Step 3: Implement the layout, JS, CSS and docs.**
- [ ] **Step 4: Run all suites and see them pass.** Run: `dotnet test CinemaTicketingSystem.Domain.Test`, then
  `dotnet test CinemaTicketingSystem.Application.Test`, then `dotnet test CinemaTicketingSystem.E2E.Tests`.
  Expected: all pass.
- [ ] **Step 5: Manual check in Chrome:** `aspire start`, full flow (hold, confirm, buy with insufficient-funds card then valid card, reserve and buy from reservation); panel shows each event live, countdown works.
