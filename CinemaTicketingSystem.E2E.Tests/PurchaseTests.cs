using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace CinemaTicketingSystem.E2E.Tests;

/// <summary>Buying tickets straight away, and every way the payment can go.</summary>
public class PurchaseTests(CinemaAppFixture app) : BrowserTest(app)
{
    [Fact]
    public async Task BuyTickets_WithAValidCard_TicketsArePaidAndTheSeatsAreTaken()
    {
        IPage page = await NewSignedInCustomerAsync();
        DateOnly day = App.Show.Day(1);
        await OpenSeatMapAsync(page, day);

        await PickSeatsAsync(page, "A1", "A2");
        Guid issuanceId = await BuyPickedSeatsAsync(page);
        await Expect(page.GetByTestId("order-total")).ToHaveTextAsync("240,00 ₺");

        await PayAsync(page, ValidCard);

        await page.WaitForURLAsync(new Regex("/my/tickets"));
        await Expect(page.GetByTestId("alert-success")).ToContainTextAsync("Ödemeniz alındı");
        // Purchases tells Ticketing through RabbitMQ; the page refreshes itself until the tickets are confirmed.
        await Expect(Issuance(page, issuanceId).GetByTestId("issuance-status"))
            .ToHaveAttributeAsync("data-status", "Paid", EventTimeout);
        await Expect(Issuance(page, issuanceId).GetByTestId("issuance-seats")).ToHaveTextAsync(new Regex("A1\\s*A2"));

        // Another customer now finds the seats taken.
        IPage other = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(other, day);
        await Expect(other.GetByTestId("seat-A1")).ToBeDisabledAsync();
        await Expect(other.GetByTestId("seat-A2")).ToBeDisabledAsync();
        await Expect(other.GetByTestId("seat-A3")).ToBeEnabledAsync();
        await Expect(other.GetByTestId("available-count")).ToHaveTextAsync("10 boş koltuk");
    }

    [Fact]
    public async Task InsufficientFunds_IsRefused_TicketsKeepWaiting_ThenAnotherCardPays()
    {
        IPage page = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(page, App.Show.Day(2));
        await PickSeatsAsync(page, "B1");
        Guid issuanceId = await BuyPickedSeatsAsync(page);

        await PayAsync(page, InsufficientFundsCard);

        await Expect(page.GetByTestId("payment-error")).ToContainTextAsync("bakiyesi yetersiz");
        Assert.Contains($"/checkout/{issuanceId}", page.Url);
        // The card number is not shown again.
        await Expect(page.GetByTestId("card-number")).ToHaveValueAsync("");

        await page.GetByTestId("nav-tickets").ClickAsync();
        await Expect(Issuance(page, issuanceId).GetByTestId("issuance-status"))
            .ToHaveAttributeAsync("data-status", "AwaitingPayment");

        await Issuance(page, issuanceId).GetByTestId("go-pay").ClickAsync();
        await PayAsync(page, ValidCard);

        await Expect(Issuance(page, issuanceId).GetByTestId("issuance-status"))
            .ToHaveAttributeAsync("data-status", "Paid", EventTimeout);
    }

    [Fact]
    public async Task DeclinedCard_IsRefusedWithItsOwnMessage()
    {
        IPage page = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(page, App.Show.Day(3));
        await PickSeatsAsync(page, "B2");
        await BuyPickedSeatsAsync(page);

        await PayAsync(page, DeclinedCard);

        await Expect(page.GetByTestId("payment-error")).ToHaveTextAsync("Ödeme reddedildi.");
        await Expect(page.GetByTestId("pay-button")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task InvalidCardDetails_AreCaughtBeforeAnyPayment()
    {
        IPage page = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(page, App.Show.Day(4));
        await PickSeatsAsync(page, "B3");
        Guid issuanceId = await BuyPickedSeatsAsync(page);

        await PayAsync(page, "1234", expiration: "13/30", cvc: "1");

        await Expect(page.GetByText("Kart numarası 13–19 rakamdan oluşmalı.")).ToBeVisibleAsync();
        await Expect(page.GetByText("Son kullanma tarihi AA/YY biçiminde olmalı.")).ToBeVisibleAsync();
        await Expect(page.GetByText("Güvenlik kodu 3 ya da 4 rakam olmalı.")).ToBeVisibleAsync();

        await page.GetByTestId("nav-tickets").ClickAsync();
        await Expect(Issuance(page, issuanceId).GetByTestId("issuance-status"))
            .ToHaveAttributeAsync("data-status", "AwaitingPayment");
    }

    [Fact]
    public async Task SeatTakenWhileAnotherCustomerWasChoosing_CannotBeBought()
    {
        DateOnly day = App.Show.Day(5);
        IPage late = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(late, day);
        await PickSeatsAsync(late, "A4");

        // Meanwhile another customer buys that seat.
        IPage early = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(early, day);
        await PickSeatsAsync(early, "A4");
        await BuyPickedSeatsAsync(early);

        await late.GetByTestId("hold-button").ClickAsync();

        await Expect(late.GetByTestId("alert-error")).ToContainTextAsync("A4 koltuğu ödeme bekleyen bir siparişe ait");
        await Expect(late.GetByTestId("seat-A4")).ToBeDisabledAsync();
        Assert.DoesNotContain("/checkout/", late.Url);
    }
}
