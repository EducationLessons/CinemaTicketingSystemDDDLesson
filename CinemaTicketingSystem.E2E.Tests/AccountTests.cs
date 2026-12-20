using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace CinemaTicketingSystem.E2E.Tests;

public class AccountTests(CinemaAppFixture app) : BrowserTest(app)
{
    [Fact]
    public async Task NewCustomer_RegistersSignsOutAndSignsInAgain()
    {
        IPage page = await NewCustomerAsync();
        string email = await RegisterAsync(page);

        await page.GetByTestId("logout").ClickAsync();
        await Expect(page.GetByTestId("nav-login")).ToBeVisibleAsync();

        await page.GetByTestId("nav-login").ClickAsync();
        await page.GetByTestId("login-email").FillAsync(email);
        await page.GetByTestId("login-password").FillAsync("Sinema12!");
        await page.GetByTestId("login-submit").ClickAsync();

        await Expect(page.GetByTestId("nav-user")).ToHaveTextAsync(email);
    }

    [Fact]
    public async Task WrongPassword_IsRefusedWithAMessage()
    {
        (string email, _) = await App.CreateAccountAsync();
        IPage page = await NewCustomerAsync();

        await page.GotoAsync("/account/login");
        await page.GetByTestId("login-email").FillAsync(email);
        await page.GetByTestId("login-password").FillAsync("Yanlis12!");
        await page.GetByTestId("login-submit").ClickAsync();

        await Expect(page.GetByTestId("login-error")).ToContainTextAsync("hatalı");
        await Expect(page.GetByTestId("nav-login")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task WeakPassword_IsRefusedBeforeTheAccountIsCreated()
    {
        IPage page = await NewCustomerAsync();
        await page.GotoAsync("/account/register");
        await page.GetByTestId("register-first-name").FillAsync("Ali");
        await page.GetByTestId("register-last-name").FillAsync("Kaya");
        await page.GetByTestId("register-email").FillAsync($"e2e-{Guid.NewGuid():N}@example.com");
        await page.GetByTestId("register-password").FillAsync("sifre");
        await page.GetByTestId("register-submit").ClickAsync();

        await Expect(page.Locator("[data-valmsg-for='Input.Password']"))
            .ToContainTextAsync(new System.Text.RegularExpressions.Regex("8–12 karakter|büyük harf"));
        await Expect(page.GetByTestId("nav-login")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task MyPages_AskAVisitorToSignIn()
    {
        IPage page = await NewCustomerAsync();

        await page.GotoAsync("/my/tickets");

        await page.WaitForURLAsync(new Regex("/account/login"));
    }
}
