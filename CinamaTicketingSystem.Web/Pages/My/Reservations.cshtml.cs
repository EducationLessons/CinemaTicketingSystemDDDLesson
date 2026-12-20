using CinemaTicketingSystem.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Web.Pages.My;

public class ReservationsModel(CinemaApiClient api) : AppPageModel
{
    public List<MyReservation> Reservations { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        ApiResult<List<MyReservation>> result = await api.GetMyReservationsAsync();
        if (result.IsUnauthorized) return await SessionExpiredAsync();
        if (!result.IsSuccess) ErrorMessage = result.Error;

        Reservations = result.Data ?? [];
        return Page();
    }

    /// <summary>Turns the reserved seats into tickets waiting for payment, then goes to the payment page.</summary>
    public async Task<IActionResult> OnPostBuyAsync(Guid reservationId)
    {
        ApiResult<Guid> issued = await api.IssueTicketsFromReservationAsync(reservationId);
        if (issued.IsUnauthorized) return await SessionExpiredAsync();
        if (issued.IsSuccess) return RedirectToPage("/Checkout", new { id = issued.Data });

        ErrorMessage = issued.Error;
        return RedirectToPage();
    }

    public static (string Text, string Css) Describe(string status)
    {
        return status switch
        {
            "Confirmed" => ("Onaylandı", "ok"),
            "Completed" => ("Biletler alındı", "done"),
            "Created" => ("Onay bekliyor", "warn"),
            "Expired" => ("Süresi doldu", "muted"),
            _ => ("İptal edildi", "muted")
        };
    }
}
