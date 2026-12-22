using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace CinemaTicketingSystem.E2E.Tests;

/// <summary>Reserving seats now and paying for them later.</summary>
public class ReservationTests(CinemaAppFixture app) : BrowserTest(app)
{
    [Fact]
    public async Task Reserve_ThenBuyFromTheReservation_CompletesTheReservation()
    {
        IPage page = await NewSignedInCustomerAsync();
        DateOnly day = App.Show.Day(6);
        await OpenSeatMapAsync(page, day);
        await PickSeatsAsync(page, "B5", "B6");

        await HoldAndConfirmAsync(page);
        await page.GetByTestId("reserve-button").ClickAsync();

        await page.WaitForURLAsync(new Regex("/my/reservations"));
        await Expect(page.GetByTestId("alert-success")).ToContainTextAsync("Rezervasyonunuz onaylandı");
        ILocator reservation = page.GetByTestId("reservation").First;
        await Expect(reservation.GetByTestId("reservation-status")).ToHaveAttributeAsync("data-status", "Confirmed");
        await Expect(reservation).ToContainTextAsync("240,00 ₺");

        // The reserved seats are no longer free for anybody else.
        IPage other = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(other, day);
        await Expect(other.GetByTestId("seat-B5")).ToBeDisabledAsync();

        await reservation.GetByTestId("buy-reservation").ClickAsync();
        await page.WaitForURLAsync(new Regex("/checkout/"));
        Guid issuanceId = Guid.Parse(page.Url.Split("/checkout/")[1]);
        await Expect(page.GetByTestId("order-total")).ToHaveTextAsync("240,00 ₺");

        await PayAsync(page, ValidCard);

        await Expect(Issuance(page, issuanceId).GetByTestId("issuance-status"))
            .ToHaveAttributeAsync("data-status", "Paid", EventTimeout);
        await Expect(Issuance(page, issuanceId)).ToContainTextAsync("Rezervasyondan");

        await page.GetByTestId("nav-reservations").ClickAsync();
        await ReloadUntilStatusAsync(page, page.GetByTestId("reservation").First.GetByTestId("reservation-status"),
            "Completed");
    }

    [Fact]
    public async Task ReservationPaidWithInsufficientFunds_StaysOpenUntilAnotherCardPays()
    {
        IPage page = await NewSignedInCustomerAsync();
        await OpenSeatMapAsync(page, App.Show.Day(9));
        await PickSeatsAsync(page, "A6");
        await HoldAndConfirmAsync(page);
        await page.GetByTestId("reserve-button").ClickAsync();
        await page.WaitForURLAsync(new Regex("/my/reservations"));

        await page.GetByTestId("reservation").First.GetByTestId("buy-reservation").ClickAsync();
        await PayAsync(page, InsufficientFundsCard);

        await Expect(page.GetByTestId("payment-error")).ToContainTextAsync("bakiyesi yetersiz");
        await page.GetByTestId("nav-reservations").ClickAsync();
        await Expect(page.GetByTestId("reservation").First.GetByTestId("reservation-status"))
            .ToHaveAttributeAsync("data-status", "Confirmed");

        await page.GetByTestId("nav-tickets").ClickAsync();
        await page.GetByTestId("go-pay").First.ClickAsync();
        await PayAsync(page, ValidCard);

        await Expect(page.GetByTestId("issuance").First.GetByTestId("issuance-status"))
            .ToHaveAttributeAsync("data-status", "Paid", EventTimeout);
    }
}
