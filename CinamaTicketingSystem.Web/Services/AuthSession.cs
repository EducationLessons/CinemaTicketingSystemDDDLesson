using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CinemaTicketingSystem.Web.Services;

/// <summary>Turns the API's sign-in answer into the web app's cookie session.</summary>
public static class AuthSession
{
    public const string AccessTokenClaim = "api_access_token";

    public static Task SignInAsync(HttpContext httpContext, string email, ApiSignIn token)
    {
        ClaimsIdentity identity = new(
            [new Claim(ClaimTypes.Name, email), new Claim(AccessTokenClaim, token.AccessToken)],
            CookieAuthenticationDefaults.AuthenticationScheme);

        // The session ends when the API token does, so the cookie never carries a token the API refuses.
        return httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { ExpiresUtc = DateTime.SpecifyKind(token.AccessTokenExpiration, DateTimeKind.Utc) });
    }

    public static Task SignOutAsync(HttpContext httpContext)
    {
        return httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
