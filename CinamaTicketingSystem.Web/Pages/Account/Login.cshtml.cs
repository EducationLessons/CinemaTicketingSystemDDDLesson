using System.ComponentModel.DataAnnotations;
using CinemaTicketingSystem.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Web.Pages.Account;

public class LoginModel(CinemaApiClient api) : AppPageModel
{
    [BindProperty] public LoginInput Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }
    public string? LoginError { get; private set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        ApiResult<ApiSignIn> result = await api.SignInAsync(Input.Email.Trim(), Input.Password);
        if (!result.IsSuccess || result.Data is null)
        {
            LoginError = result.Error ?? "E-posta adresi veya şifre hatalı.";
            return Page();
        }

        await AuthSession.SignInAsync(HttpContext, Input.Email.Trim(), result.Data);
        return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
    }

    public sealed class LoginInput
    {
        [Required(ErrorMessage = "E-posta adresinizi yazın.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yazın.")]
        [Display(Name = "E-posta")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Şifrenizi yazın.")]
        [DataType(DataType.Password)]
        [Display(Name = "Şifre")]
        public string Password { get; set; } = "";
    }
}
