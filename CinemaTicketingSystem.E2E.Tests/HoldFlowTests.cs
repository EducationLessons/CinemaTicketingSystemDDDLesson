using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace CinemaTicketingSystem.E2E.Tests;

/// <summary>Holding seats step by step: the hold, its countdown, confirming it and letting it go.</summary>
public class HoldFlowTests(CinemaAppFixture app) : BrowserTest(app)
{
    [Fact]
    public async Task Hold_StartsCountdown_ThenConfirmEnablesBuy()
    {
        IPage page = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(page, App.Show.Day(10));
        await PickSeatsAsync(page, "A1");

        await page.GetByTestId("hold-button").ClickAsync();

        await Expect(page.GetByTestId("hold-status")).ToContainTextAsync("onay bekliyor");
        await Expect(page.GetByTestId("hold-countdown")).ToHaveTextAsync(new Regex(@"^0[45]:\d\d$"));
        await Expect(page.GetByTestId("confirm-button")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("buy-button")).ToHaveCountAsync(0);

        await page.GetByTestId("confirm-button").ClickAsync();

        await Expect(page.GetByTestId("hold-status")).ToContainTextAsync("Onaylandı");
        await Expect(page.GetByTestId("buy-button")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("reserve-button")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Reload_KeepsTheCountdownRunning()
    {
        IPage page = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(page, App.Show.Day(11));
        await PickSeatsAsync(page, "A2");
        await page.GetByTestId("hold-button").ClickAsync();
        await Expect(page.GetByTestId("hold-countdown")).ToBeVisibleAsync();

        await Task.Delay(3000);
        await page.ReloadAsync();

        string shown = await page.GetByTestId("hold-countdown").InnerTextAsync();
        TimeSpan left = TimeSpan.ParseExact(shown, @"mm\:ss", null);
        Assert.True(left <= TimeSpan.FromSeconds(298), $"Countdown restarted: {shown}");
    }

    [Fact]
    public async Task CancelHold_FreesTheSeats()
    {
        IPage page = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(page, App.Show.Day(12));
        await PickSeatsAsync(page, "A1");
        await page.GetByTestId("hold-button").ClickAsync();
        await Expect(page.GetByTestId("hold-status")).ToBeVisibleAsync();

        await page.GetByTestId("cancel-hold-button").ClickAsync();

        await Expect(page.GetByTestId("hold-button")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("seat-A1")).ToBeEnabledAsync();
        await Expect(page.GetByTestId("hold-status")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task EventStream_StaysOpenPast30Seconds()
    {
        IPage watcher = await NewCustomerAsync();
        await watcher.GotoAsync("/");
        // Reads the relayed stream for 40 s and keeps every chunk, as the panel's EventSource would.
        await watcher.EvaluateAsync(@"() => {
            window.__chunks = '';
            fetch('/events/stream').then(async response => {
                const reader = response.body.getReader();
                const decoder = new TextDecoder();
                for (;;) { const { value, done } = await reader.read(); if (done) break; window.__chunks += decoder.decode(value); }
            });
        }");

        await Task.Delay(TimeSpan.FromSeconds(35));
        IPage page = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(page, App.Show.Day(13));
        await PickSeatsAsync(page, "B1");
        await page.GetByTestId("hold-button").ClickAsync();
        await Expect(page.GetByTestId("hold-status")).ToBeVisibleAsync();

        await watcher.WaitForFunctionAsync("() => window.__chunks.includes('SeatHoldStartedEvent')", null,
            new PageWaitForFunctionOptions { Timeout = 10_000 });
    }
}
