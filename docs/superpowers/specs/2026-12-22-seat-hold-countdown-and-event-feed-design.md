# Seat hold countdown and live event feed: design

Approved 2026-12-22.

## Intent

This is a teaching project. The web UI should make the booking flow visible. Today `Shows/Detail` cancels,
holds and confirms in one POST and goes straight to payment, so neither the hold nor its time limit is visible.
The UI should show:

1. The seat hold and its countdown.
2. Every domain event and integration event the system raises, with its payload.
3. Which aggregate and bounded context raised each event, and which handlers listen to it, with their bounded
   contexts.

## Goals

- Seat flow on `Shows/Detail`:
  1. The customer selects seats and clicks "Koltukları tut". The hold starts (`Pending`) and a 5:00 countdown starts.
  2. "Onayla" confirms the hold (`Confirmed`). The countdown restarts at 5:00.
  3. The customer clicks "Satın al" (to checkout) or "Rezerve et".
  4. "Vazgeç" cancels the hold. When the countdown reaches zero, the hold is gone and the seat selection resets.
- An event panel on every page. It is a collapsible side panel with one card per event, newest first:
  - the event name, and its kind (domain or integration);
  - for integration events, its stage: written to the outbox, published to RabbitMQ, or handled by a subscriber;
  - the bounded context and aggregate that raised it;
  - the payload JSON, collapsible;
  - the listeners: handler name and bounded context. "Dinleyen yok" when there is none.
- The feed shows every event in the system: background jobs (expired holds, overdue payments) and other users included.
- The panel is open by default on every page, so students see each action's events the moment it happens.

## Non-goals

- Lesson-note boxes, event summaries from XML docs, aggregate-state captions (considered, dropped 2026-12-22: the point is seeing actions live).

- Persistence. The feed is lost when the API restarts.
- Per-user filtering or correlation ids.
- Mobile layout (desktop only, see the earlier decision).

## Anti-goals

- A hand-written list of listeners. The listeners must come from the code: domain-event handler registrations in DI,
  and integration-event subscriptions (`IntegrationEventSubscription`). Otherwise the panel can lie.
- Changing domain behaviour to suit the UI. The hold rules (5 min pending, 5 min confirmed) stay as they are.

## Approaches

- **A, chosen: in-memory feed in the API plus SSE.** Events are captured in four places:
  - the domain-event dispatch (`DomainEventsInterceptor` and `DomainEventDispatcher`);
  - the outbox write (`IntegrationEventsToOutboxInterceptor`);
  - the outbox publish (`OutboxPublisherHostedService`);
  - the consumer handling (`RabbitMqConsumerHostedService`).

  A singleton ring buffer keeps the last 200 entries. `GET /events/stream` streams them as Server-Sent Events. The web
  app relays the stream on its own origin, so there is no CORS and no new package. All bounded contexts run in the
  single Host process, so in-memory is enough.
- **B: SignalR hub.** The capture points are the same. The browser connects to the API directly, so this needs CORS,
  an external API endpoint and a JS client package. It adds nothing for the lesson over A.
- **C: `EventLog` table plus polling.** The events survive restarts. It needs a migration, a DB write per event and
  about 1 s of lag. It is too heavy for a teaching demo.

## Decided

- Hold flow as described above, on the existing API endpoints: `seatholds`, `seatholds/confirm`,
  `seatholds/cancel`.
- The countdown uses the hold's real `ExpiresAt`. The page needs the customer's live holds for the screening. If no
  endpoint returns them yet, one is added in Ticketing.
- The feed covers all system events.

## Left to the builder

- The exact shape of the feed entry and the SSE event format.
- How the web relay streams from the API. The standard resilience handler's timeouts must not cut the long-lived
  stream.
- How to derive the bounded context: from the namespace of the event, the aggregate and the handler.
- Panel styling, following the existing `site.css`.
- Tests:
  - unit tests for the feed and the listener lookup;
  - an E2E test: hold, then see the countdown, then see `SeatHoldStartedEvent` in the panel; and after buying, see
    `TicketIssuanceCreatedIntegrationEvent` with its Purchases listener.
