using System.Net.Http.Headers;

namespace CinemaTicketingSystem.Web.Services;

/// <summary>Sends the signed-in user's API access token, kept in the web app's cookie, with every API call.</summary>
public sealed class ApiTokenHandler(IHttpContextAccessor httpContextAccessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        string? token = httpContextAccessor.HttpContext?.User.FindFirst(AuthSession.AccessTokenClaim)?.Value;
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return base.SendAsync(request, cancellationToken);
    }
}
