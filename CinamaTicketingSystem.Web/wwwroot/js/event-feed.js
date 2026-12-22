// Live events panel: every domain and integration event of the system, as it happens (Server-Sent Events).
// A domain event gets one card. An integration event gets one card for its whole journey (outbox, RabbitMQ,
// each subscriber's handler); its stages arrive as separate entries with the same correlation id.
(function () {
    const panel = document.getElementById("event-feed");
    if (!panel) return;

    const MaxCards = 200;
    const list = panel.querySelector("[data-feed-list]");
    const empty = panel.querySelector("[data-feed-empty]");
    const toggle = document.querySelector("[data-feed-toggle]");
    const badge = document.querySelector("[data-feed-count]");
    const integrationCards = new Map();

    // Stages in the order they really happen; messages can arrive out of it (the consumer can be faster than the
    // publisher's own bookkeeping), so a stage is placed by this order, not by arrival.
    const stageOrder = ["StoredInOutbox", "Published", "Handled"];
    const stageText = {
        StoredInOutbox: "Outbox'a yazıldı",
        Published: "RabbitMQ'ya gönderildi",
        Handled: "İşlendi"
    };

    // Open unless the visitor closed it before.
    setOpen(localStorage.getItem("eventFeedOpen") !== "false");
    toggle?.addEventListener("click", () => setOpen(panel.hidden));

    function setOpen(open) {
        panel.hidden = !open;
        document.body.classList.toggle("feed-open", open);
        toggle?.setAttribute("aria-expanded", String(open));
        localStorage.setItem("eventFeedOpen", String(open));
    }

    function el(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        return node;
    }

    function prettyJson(text) {
        try {
            return JSON.stringify(JSON.parse(text), null, 2);
        } catch {
            return text;
        }
    }

    function newCard(entry) {
        const isDomain = entry.kind === "Domain";
        const card = el("li", `event-card ${isDomain ? "domain" : "integration"}`);
        card.setAttribute("data-testid", "event-card");
        card.dataset.eventName = entry.eventName;

        const head = el("header", "event-head");
        head.append(el("span", "event-kind", isDomain ? "Domain" : "Integration"));
        head.append(el("strong", "event-name", entry.eventName));
        head.append(el("time", "event-time", new Date(entry.occurredAtUtc).toLocaleTimeString("tr-TR")));
        card.append(head);

        card.append(el("p", "event-source", source(entry)));

        if (!isDomain) card.append(el("ol", "event-stages"));

        card.append(el("p", "event-label", "Dinleyenler"));
        if (entry.listeners.length === 0) {
            card.append(el("p", "event-no-listener", "Dinleyen yok"));
        } else {
            const listeners = el("ul", "event-listeners");
            entry.listeners.forEach(listener => {
                const item = el("li", "", `${listener.handler} (${listener.boundedContext})`);
                item.setAttribute("data-testid", "event-listener");
                listeners.append(item);
            });
            card.append(listeners);
        }

        const details = el("details", "event-payload");
        details.append(el("summary", "", "Payload"));
        details.append(el("pre", "", prettyJson(entry.payload)));
        card.append(details);
        return card;
    }

    function source(entry) {
        return entry.sourceAggregate
            ? `${entry.sourceBoundedContext ?? "?"} · ${entry.sourceAggregate}`
            : "Kaynak: outbox kaydı";
    }

    function addStage(card, entry) {
        const text = entry.stage === "Handled" ? `${stageText.Handled}: ${entry.handledBy}` : stageText[entry.stage];
        const item = el("li", `stage stage-${entry.stage}`, text);
        item.dataset.order = String(stageOrder.indexOf(entry.stage));
        item.title = new Date(entry.occurredAtUtc).toLocaleTimeString("tr-TR");
        const stages = card.querySelector(".event-stages");
        const after = Array.from(stages.children).find(stage => Number(stage.dataset.order) > Number(item.dataset.order));
        stages.insertBefore(item, after ?? null);

        // The outbox entry is the one that knows the aggregate that raised the event.
        if (entry.sourceAggregate) card.querySelector(".event-source").textContent = source(entry);
    }

    function show(entry, fresh) {
        let card;
        if (entry.kind === "Integration" && entry.correlationId) {
            card = integrationCards.get(entry.correlationId);
            if (!card) {
                card = newCard(entry);
                integrationCards.set(entry.correlationId, card);
                list.prepend(card);
            }
            addStage(card, entry);
        } else {
            card = newCard(entry);
            list.prepend(card);
        }
        if (fresh) card.classList.add("fresh");

        while (list.children.length > MaxCards) {
            const last = list.lastElementChild;
            integrationCards.forEach((value, key) => { if (value === last) integrationCards.delete(key); });
            last.remove();
        }

        if (empty) empty.hidden = list.children.length > 0;
        if (badge) badge.textContent = String(list.children.length);
    }

    // The SSE id is "{bootId}:{sequence}". When the visitor takes a step (submits a form), the last id shown is
    // marked; on the pages that follow, events after the mark are the step's own and are marked new. Events that
    // arrive while a page is open are new too. (The mark is taken at submit, not per message: the old page often
    // receives the step's event live just before the redirect.)
    function parseId(id) {
        const colon = (id || "").lastIndexOf(":");
        return colon > 0 ? { boot: id.slice(0, colon), seq: Number(id.slice(colon + 1)) } : null;
    }

    const mark = parseId(sessionStorage.getItem("eventFeedMark"));
    const openedAt = Date.now();
    let lastShown = null;
    let lastShownId = null;

    document.addEventListener("submit", () => {
        if (lastShownId) sessionStorage.setItem("eventFeedMark", lastShownId);
    }, true);

    function onFeed(message) {
        const id = parseId(message.lastEventId);
        // A reconnect after a restart replays the backlog; skip what this page has already shown.
        if (id && lastShown && id.boot === lastShown.boot && id.seq <= lastShown.seq) return;

        let entry;
        try {
            entry = JSON.parse(message.data);
        } catch {
            return;
        }

        const afterMark = id && mark && (id.boot !== mark.boot || id.seq > mark.seq);
        const arrivedLive = Date.now() - openedAt > 1500;
        show(entry, Boolean(afterMark) || arrivedLive);

        if (id) {
            lastShown = id;
            lastShownId = message.lastEventId;
        }
    }

    // EventSource reconnects by itself, sending the last id it saw. It gives up only when the server answers
    // with an error; then a new one is opened after a pause, so the panel survives an API restart.
    function connect() {
        const stream = new EventSource("/events/stream");
        stream.addEventListener("feed", onFeed);
        stream.addEventListener("error", () => {
            if (stream.readyState === EventSource.CLOSED) setTimeout(connect, 3000);
        });
    }

    connect();
})();
