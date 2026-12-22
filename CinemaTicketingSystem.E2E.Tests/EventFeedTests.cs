using static Microsoft.Playwright.Assertions;

namespace CinemaTicketingSystem.E2E.Tests;

/// <summary>The events panel: every step a customer takes shows up live, with its payload and its listeners.</summary>
public class EventFeedTests(CinemaAppFixture app) : BrowserTest(app)
{
    private static ILocator Card(IPage page, string eventName, string payloadText)
    {
        return page.Locator($"[data-testid=event-card][data-event-name='{eventName}']")
            .Filter(new LocatorFilterOptions { HasText = payloadText });
    }

    [Fact]
    public async Task Panel_IsOpenByDefault()
    {
        IPage page = await NewCustomerAsync();
        await page.GotoAsync("/");

        await Expect(page.GetByTestId("event-feed")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task HoldingASeat_ShowsSeatHoldStartedEvent_WithNoListener()
    {
        IPage page = await NewSignedInCustomerAsync();
        DateOnly day = App.Show.Day(14);
        await OpenSeatMapAsync(page, day);
        await PickSeatsAsync(page, "A1");

        await page.GetByTestId("hold-button").ClickAsync();

        ILocator card = Card(page, "SeatHoldStartedEvent", $"\"screeningDate\": \"{day:yyyy-MM-dd}\"");
        await Expect(card).ToHaveCountAsync(1);
        await Expect(card).ToContainTextAsync("Ticketing · SeatHold");
        await Expect(card).ToContainTextAsync("Dinleyen yok");
        await Expect(card).ToContainTextAsync("\"row\": \"A\"");
    }

    [Fact]
    public async Task BuyingTickets_ShowsIntegrationEventReachingPurchases()
    {
        IPage page = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(page, App.Show.Day(15));
        await PickSeatsAsync(page, "B2");

        Guid issuanceId = await BuyPickedSeatsAsync(page);

        ILocator card = Card(page, "TicketIssuanceCreatedIntegrationEvent", issuanceId.ToString());
        await Expect(card).ToHaveCountAsync(1);
        await Expect(card.GetByTestId("event-listener"))
            .ToContainTextAsync("TicketIssuanceCreatedIntegrationEventHandler (Purchases)");
        await Expect(card).ToContainTextAsync("İşlendi: TicketIssuanceCreatedIntegrationEventHandler",
            new LocatorAssertionsToContainTextOptions { Timeout = 15_000 });
    }

    [Fact]
    public async Task AfterAStep_OnlyItsEventsAreMarkedNew()
    {
        IPage page = await NewSignedInCustomerAsync();
        DateOnly day = App.Show.Day(16);
        await OpenSeatMapAsync(page, day);
        await Expect(page.Locator("[data-testid=event-card]").First).ToBeVisibleAsync();
        await PickSeatsAsync(page, "A3");

        await page.GetByTestId("hold-button").ClickAsync();

        ILocator card = Card(page, "SeatHoldStartedEvent", $"\"screeningDate\": \"{day:yyyy-MM-dd}\"");
        await Expect(card).ToHaveClassAsync(new System.Text.RegularExpressions.Regex(@"\bfresh\b"));
        // The events of earlier steps are still listed, but not marked new.
        await Expect(page.Locator("[data-testid=event-card]:not(.fresh)").First).ToBeVisibleAsync();
    }
}
