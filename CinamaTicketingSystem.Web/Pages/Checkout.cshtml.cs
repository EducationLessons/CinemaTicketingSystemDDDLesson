using System.ComponentModel.DataAnnotations;
using CinemaTicketingSystem.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Web.Pages;

public class CheckoutModel(CinemaApiClient api) : AppPageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public CardInput Card { get; set; } = new();

    public MyIssuance? Issuance { get; private set; }
    public string? PaymentError { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        return await LoadAsync() ?? Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (await LoadAsync() is { } stop) return stop;
        if (!ModelState.IsValid) return Page();

        ApiResult<object> paid = await api.PayAsync(Id, Issuance!.TotalPrice,
            new PaymentCard(Digits(Card.Number), Card.HolderName.Trim(), Card.Expiration.Trim(), Card.SecurityCode.Trim()));

        if (paid.IsUnauthorized) return await SessionExpiredAsync();
        if (!paid.IsSuccess)
        {
            // The card is never shown again; the customer types it or another one.
            PaymentError = paid.Error;
            Card.Number = "";
            Card.SecurityCode = "";
            ModelState.Clear();
            return Page();
        }

        SuccessMessage = "Ödemeniz alındı. Biletleriniz onaylanıyor.";
        return RedirectToPage("/My/Tickets", new { paid = Id });
    }

    /// <summary>Loads the tickets to pay; anything else than "waiting for payment" leaves the page.</summary>
    private async Task<IActionResult?> LoadAsync()
    {
        ApiResult<List<MyIssuance>> issuances = await api.GetMyIssuancesAsync();
        if (issuances.IsUnauthorized) return await SessionExpiredAsync();

        Issuance = issuances.Data?.FirstOrDefault(issuance => issuance.TicketIssuanceId == Id);
        if (Issuance is null)
        {
            ErrorMessage = issuances.Error ?? "Bilet kaydı bulunamadı.";
            return RedirectToPage("/My/Tickets");
        }

        if (Issuance.Status == IssuanceStatus.AwaitingPayment) return null;

        ErrorMessage = Issuance.Status switch
        {
            IssuanceStatus.Paid => "Bu biletlerin ödemesi zaten yapılmış.",
            IssuanceStatus.PaymentOverdue => "Bu biletler için ödeme süresi doldu.",
            _ => "Bu bilet kaydı iptal edildi."
        };
        return RedirectToPage("/My/Tickets");
    }

    private static string Digits(string value)
    {
        return new string(value.Where(char.IsDigit).ToArray());
    }

    public sealed class CardInput
    {
        [Required(ErrorMessage = "Kart üzerindeki ismi yazın.")]
        [Display(Name = "Kart üzerindeki isim")]
        public string HolderName { get; set; } = "";

        [Required(ErrorMessage = "Kart numarasını yazın.")]
        [RegularExpression(@"^[\d ]{13,23}$", ErrorMessage = "Kart numarası 13–19 rakamdan oluşmalı.")]
        [Display(Name = "Kart numarası")]
        public string Number { get; set; } = "";

        [Required(ErrorMessage = "Son kullanma tarihini yazın.")]
        [RegularExpression(@"^(0[1-9]|1[0-2])\/\d{2}$", ErrorMessage = "Son kullanma tarihi AA/YY biçiminde olmalı.")]
        [Display(Name = "Son kullanma (AA/YY)")]
        public string Expiration { get; set; } = "";

        [Required(ErrorMessage = "Güvenlik kodunu yazın.")]
        [RegularExpression(@"^\d{3,4}$", ErrorMessage = "Güvenlik kodu 3 ya da 4 rakam olmalı.")]
        [Display(Name = "Güvenlik kodu")]
        public string SecurityCode { get; set; } = "";
    }
}
