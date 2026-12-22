using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace CinemaTicketingSystem.E2E.Tests;

/// <summary>What every browser scenario needs: a fresh browser session and the steps a customer takes.</summary>
[Collection(CinemaAppCollection.Name)]
public abstract class BrowserTest(CinemaAppFixture app) : IAsyncLifetime
{
    public const string ValidCard = "4111 1111 1111 1111";
    public const string InsufficientFundsCard = "4000 0000 0000 9995";
    public const string DeclinedCard = "4000 0000 0000 0002";

    /// <summary>Waits long enough for an integration event to travel through RabbitMQ.</summary>
    protected static readonly LocatorAssertionsToHaveAttributeOptions EventTimeout = new() { Timeout = 45_000 };

    private readonly List<IBrowserContext> _contexts = [];
    protected CinemaAppFixture App { get; } = app;

    public Task InitializeAsync()
    {
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        foreach (IBrowserContext context in _contexts) await context.DisposeAsync();
    }

    /// <summary>A browser session of its own, as a separate customer would have.</summary>
    protected async Task<IPage> NewCustomerAsync()
    {
        IBrowserContext context = await App.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = App.WebUrl.ToString(),
            Locale = "tr-TR"
        });
        context.SetDefaultTimeout(15_000);
        _contexts.Add(context);
        return await context.NewPageAsync();
    }

    protected static async Task<string> RegisterAsync(IPage page)
    {
        string email = $"e2e-{Guid.NewGuid():N}@example.com";
        await page.GotoAsync("/account/register");
        await page.GetByTestId("register-first-name").FillAsync("Ayşe");
        await page.GetByTestId("register-last-name").FillAsync("Yılmaz");
        await page.GetByTestId("register-email").FillAsync(email);
        await page.GetByTestId("register-password").FillAsync("Sinema12!");
        await page.GetByTestId("register-submit").ClickAsync();
        await Expect(page.GetByTestId("nav-user")).ToHaveTextAsync(email);
        return email;
    }

    protected async Task<IPage> NewSignedInCustomerAsync()
    {
        IPage page = await NewCustomerAsync();
        await RegisterAsync(page);
        return page;
    }

    protected async Task OpenSeatMapAsync(IPage page, DateOnly day)
    {
        await page.GotoAsync($"/shows/{App.Show.Id}?date={day:yyyy-MM-dd}");
        await Expect(page.GetByTestId("show-title")).ToHaveTextAsync(App.Show.Title);
    }

    protected static async Task PickSeatsAsync(IPage page, params string[] seats)
    {
        foreach (string seat in seats) await page.GetByTestId($"seat-{seat}").CheckAsync();
    }

    /// <summary>Holds the picked seats, then confirms the hold: the steps before buying or reserving.</summary>
    protected static async Task HoldAndConfirmAsync(IPage page)
    {
        await page.GetByTestId("hold-button").ClickAsync();
        await Expect(page.GetByTestId("hold-status")).ToContainTextAsync("onay bekliyor");
        await page.GetByTestId("confirm-button").ClickAsync();
        await Expect(page.GetByTestId("hold-status")).ToContainTextAsync("Onaylandı");
    }

    /// <summary>Buys the picked seats up to the payment page and answers the id of the tickets to pay.</summary>
    protected static async Task<Guid> BuyPickedSeatsAsync(IPage page)
    {
        await HoldAndConfirmAsync(page);
        await page.GetByTestId("buy-button").ClickAsync();
        await page.WaitForURLAsync(new Regex("/checkout/"));
        return Guid.Parse(page.Url.Split("/checkout/")[1].Split('?')[0]);
    }

    protected static async Task PayAsync(IPage page, string cardNumber, string expiration = "12/30", string cvc = "123")
    {
        await page.GetByTestId("card-holder").FillAsync("Ayşe Yılmaz");
        await page.GetByTestId("card-number").FillAsync(cardNumber);
        await page.GetByTestId("card-expiration").FillAsync(expiration);
        await page.GetByTestId("card-cvc").FillAsync(cvc);
        await page.GetByTestId("pay-button").ClickAsync();
    }

    protected static ILocator Issuance(IPage page, Guid id)
    {
        return page.Locator($"[data-testid=issuance][data-id='{id}']");
    }

    /// <summary>Reloads a page until an item reaches a state that an integration event brings.</summary>
    protected static async Task ReloadUntilStatusAsync(IPage page, ILocator status, string expected, int seconds = 45)
    {
        DateTime until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            if (await status.GetAttributeAsync("data-status") == expected) return;
            await Task.Delay(1000);
            await page.ReloadAsync();
        }

        await Expect(status).ToHaveAttributeAsync("data-status", expected);
    }
}
