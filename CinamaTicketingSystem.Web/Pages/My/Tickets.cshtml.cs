using CinemaTicketingSystem.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Web.Pages.My;

public class TicketsModel(CinemaApiClient api) : AppPageModel
{
    /// <summary>Set right after a payment: Ticketing confirms the tickets a moment later, through an event.</summary>
    [BindProperty(SupportsGet = true)] public Guid? Paid { get; set; }

    public List<MyIssuance> Issuances { get; private set; } = [];

    public bool WaitingForConfirmation =>
        Paid is { } id && Issuances.Any(issuance => issuance.TicketIssuanceId == id && issuance.Status == IssuanceStatus.AwaitingPayment);

    public async Task<IActionResult> OnGetAsync()
    {
        ApiResult<List<MyIssuance>> result = await api.GetMyIssuancesAsync();
        if (result.IsUnauthorized) return await SessionExpiredAsync();
        if (!result.IsSuccess) ErrorMessage = result.Error;

        Issuances = result.Data ?? [];
        return Page();
    }

    public static (string Text, string Css) Describe(string status)
    {
        return status switch
        {
            IssuanceStatus.Paid => ("Ödendi", "ok"),
            IssuanceStatus.AwaitingPayment => ("Ödeme bekleniyor", "warn"),
            IssuanceStatus.PaymentOverdue => ("Ödeme süresi doldu", "muted"),
            _ => ("İptal edildi", "muted")
        };
    }
}
