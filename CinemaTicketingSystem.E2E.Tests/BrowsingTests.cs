using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace CinemaTicketingSystem.E2E.Tests;

public class BrowsingTests(CinemaAppFixture app) : BrowserTest(app)
{
    [Fact]
    public async Task Visitor_SeesTheShowAndItsSeatMap_AndIsAskedToSignInToBook()
    {
        IPage page = await NewCustomerAsync();
        DateOnly day = App.Show.Day(7);

        await page.GotoAsync("/");
        ILocator card = page.Locator($"[data-testid=show-card][data-title='{App.Show.Title}']");
        await Expect(card).ToContainTextAsync("20:00");
        await Expect(card).ToContainTextAsync("120,00 ₺");

        await card.GetByTestId("choose-seats").ClickAsync();
        await Expect(page.GetByTestId("show-title")).ToHaveTextAsync(App.Show.Title);
        await Expect(page.GetByTestId("available-count")).ToHaveTextAsync("12 boş koltuk");
        // Before signing in no seat can be picked.
        await Expect(page.GetByTestId("seat-A1")).ToBeDisabledAsync();

        await page.GotoAsync($"/shows/{App.Show.Id}?date={day:yyyy-MM-dd}");
        await page.GetByTestId("login-to-book").ClickAsync();
        await page.WaitForURLAsync(new Regex("/account/login"));
        (string email, string password) = await App.CreateAccountAsync();
        await page.GetByTestId("login-email").FillAsync(email);
        await page.GetByTestId("login-password").FillAsync(password);
        await page.GetByTestId("login-submit").ClickAsync();

        // Back on the same seat map, now able to pick.
        await page.WaitForURLAsync(new Regex($"/shows/{App.Show.Id}"));
        await Expect(page.GetByTestId("date-input")).ToHaveValueAsync($"{day:yyyy-MM-dd}");
        await Expect(page.GetByTestId("seat-A1")).ToBeEnabledAsync();
    }

    [Fact]
    public async Task SeatSelection_UpdatesTheTotal_AndStopsAtTenSeats()
    {
        IPage page = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(page, App.Show.Day(8));
        await Expect(page.GetByTestId("hold-button")).ToBeDisabledAsync();

        await PickSeatsAsync(page, "A1", "A2");
        await Expect(page.Locator("[data-summary-total]")).ToHaveTextAsync("240,00 ₺");
        await Expect(page.GetByTestId("hold-button")).ToBeEnabledAsync();

        await PickSeatsAsync(page, "A3", "A4", "A5", "A6", "B1", "B2", "B3", "B4");
        await Expect(page.Locator("[data-summary-total]")).ToHaveTextAsync("1.200,00 ₺");
        await Expect(page.GetByTestId("seat-B5")).ToBeDisabledAsync();
    }
}
