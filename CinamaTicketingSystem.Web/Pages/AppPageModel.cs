using CinemaTicketingSystem.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CinemaTicketingSystem.Web.Pages;

/// <summary>Messages that survive a redirect, and the answer to an API token that has expired.</summary>
public abstract class AppPageModel : PageModel
{
    [TempData] public string? SuccessMessage { get; set; }
    [TempData] public string? ErrorMessage { get; set; }

    protected async Task<IActionResult> SessionExpiredAsync()
    {
        await AuthSession.SignOutAsync(HttpContext);
        ErrorMessage = "Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.";
        return RedirectToPage("/Account/Login", new { returnUrl = Request.Path + Request.QueryString });
    }
}
