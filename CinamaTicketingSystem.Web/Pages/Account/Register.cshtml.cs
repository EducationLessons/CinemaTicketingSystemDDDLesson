using System.ComponentModel.DataAnnotations;
using CinemaTicketingSystem.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Web.Pages.Account;

public class RegisterModel(CinemaApiClient api) : AppPageModel
{
    [BindProperty] public RegisterInput Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }
    public string? RegisterError { get; private set; }

    public void OnGet()
    {
    }

    /// <summary>Creates the account and signs the new customer in straight away.</summary>
    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        string email = Input.Email.Trim();
        ApiResult<object> created = await api.SignUpAsync(email, Input.Password, Input.FirstName.Trim(), Input.LastName.Trim());
        if (!created.IsSuccess)
        {
            RegisterError = created.Error;
            return Page();
        }

        ApiResult<ApiSignIn> signedIn = await api.SignInAsync(email, Input.Password);
        if (signedIn.Data is null)
        {
            SuccessMessage = "Hesabınız oluşturuldu. Lütfen giriş yapın.";
            return RedirectToPage("/Account/Login", new { returnUrl = ReturnUrl });
        }

        await AuthSession.SignInAsync(HttpContext, email, signedIn.Data);
        SuccessMessage = "Hoş geldiniz! Hesabınız oluşturuldu.";
        return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
    }

    public sealed class RegisterInput
    {
        [Required(ErrorMessage = "Adınızı yazın.")]
        [Display(Name = "Ad")]
        public string FirstName { get; set; } = "";

        [Required(ErrorMessage = "Soyadınızı yazın.")]
        [Display(Name = "Soyad")]
        public string LastName { get; set; } = "";

        [Required(ErrorMessage = "E-posta adresinizi yazın.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yazın.")]
        [Display(Name = "E-posta")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Bir şifre belirleyin.")]
        [StringLength(12, MinimumLength = 8, ErrorMessage = "Şifre 8–12 karakter olmalı.")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).*$",
            ErrorMessage = "Şifre büyük harf, küçük harf, rakam ve sembol içermeli.")]
        [DataType(DataType.Password)]
        [Display(Name = "Şifre")]
        public string Password { get; set; } = "";
    }
}
