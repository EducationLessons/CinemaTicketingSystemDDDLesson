using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CinemaTicketingSystem.Web.Services;

/// <summary>Typed client of the cinema API. Every call answers with an <see cref="ApiResult{T}" />, never throws for an API error.</summary>
public sealed class CinemaApiClient(HttpClient http, ILogger<CinemaApiClient> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<ApiResult<object>> SignUpAsync(string email, string password, string firstName, string lastName)
    {
        return SendAsync<object>(HttpMethod.Post, "api/v1/accounts/auth/signup",
            new { email, password, firstName, lastName });
    }

    public Task<ApiResult<ApiSignIn>> SignInAsync(string email, string password)
    {
        return SendAsync<ApiSignIn>(HttpMethod.Post, "api/v1/accounts/auth/signin", new { email, password });
    }

    public Task<ApiResult<List<ShowSummary>>> GetShowsAsync()
    {
        return SendAsync<List<ShowSummary>>(HttpMethod.Get, "api/v1/ticketing/shows");
    }

    public Task<ApiResult<SeatMap>> GetSeatMapAsync(Guid showId, DateOnly date)
    {
        return SendAsync<SeatMap>(HttpMethod.Get,
            $"api/v1/ticketing/shows/{showId}/seats?screeningDate={date:yyyy-MM-dd}");
    }

    public Task<ApiResult<object>> HoldSeatsAsync(Guid showId, DateOnly date, IEnumerable<Seat> seats)
    {
        return SendAsync<object>(HttpMethod.Post, "api/v1/ticketing/seatholds",
            new
            {
                seatPositions = seats.Select(seat => new { row = seat.Row, number = seat.Number }),
                scheduledMovieShowId = showId,
                screeningDate = date
            });
    }

    public Task<ApiResult<object>> ConfirmHoldAsync(Guid showId, DateOnly date)
    {
        return SendAsync<object>(HttpMethod.Post, "api/v1/ticketing/seatholds/confirm",
            new { scheduledMovieShowId = showId, screeningDate = date });
    }

    public Task<ApiResult<List<MySeatHold>>> GetMySeatHoldsAsync(Guid showId, DateOnly date)
    {
        return SendAsync<List<MySeatHold>>(HttpMethod.Get,
            $"api/v1/ticketing/seatholds/mine?scheduledMovieShowId={showId}&screeningDate={date:yyyy-MM-dd}");
    }

    public Task<ApiResult<object>> CancelHoldsAsync(Guid showId, DateOnly date)
    {
        return SendAsync<object>(HttpMethod.Post, "api/v1/ticketing/seatholds/cancel",
            new { scheduledMovieShowId = showId, screeningDate = date });
    }

    public async Task<ApiResult<Guid>> IssueTicketsAsync(Guid showId, DateOnly date)
    {
        ApiResult<IssuanceCreated> result = await SendAsync<IssuanceCreated>(HttpMethod.Post,
            "api/v1/ticketing/issuance", new { scheduledMovieShowId = showId, screeningDate = date });
        return new ApiResult<Guid>(result.Status, result.Data?.CreatedTicketIssuanceId ?? Guid.Empty, result.Error);
    }

    public async Task<ApiResult<Guid>> IssueTicketsFromReservationAsync(Guid reservationId)
    {
        ApiResult<IssuanceCreated> result = await SendAsync<IssuanceCreated>(HttpMethod.Post,
            $"api/v1/ticketing/reservation/{reservationId}/issuance");
        return new ApiResult<Guid>(result.Status, result.Data?.CreatedTicketIssuanceId ?? Guid.Empty, result.Error);
    }

    public async Task<ApiResult<Guid>> ReserveAsync(Guid showId, DateOnly date)
    {
        ApiResult<ReservationCreated> result = await SendAsync<ReservationCreated>(HttpMethod.Post,
            "api/v1/ticketing/reservation", new { scheduledMovieShowId = showId, screeningDate = date });
        return new ApiResult<Guid>(result.Status, result.Data?.ReservationId ?? Guid.Empty, result.Error);
    }

    public Task<ApiResult<object>> ConfirmReservationAsync(Guid reservationId)
    {
        return SendAsync<object>(HttpMethod.Post, $"api/v1/ticketing/reservation/confirm/{reservationId}");
    }

    public Task<ApiResult<List<MyIssuance>>> GetMyIssuancesAsync()
    {
        return SendAsync<List<MyIssuance>>(HttpMethod.Get, "api/v1/ticketing/my/issuances");
    }

    public Task<ApiResult<List<MyReservation>>> GetMyReservationsAsync()
    {
        return SendAsync<List<MyReservation>>(HttpMethod.Get, "api/v1/ticketing/my/reservations");
    }

    /// <summary>
    ///     Purchases learns about new tickets through an integration event, a moment after they are issued. Until
    ///     then it answers "not found" without charging the card, so that answer is retried for a few seconds.
    /// </summary>
    public async Task<ApiResult<object>> PayAsync(Guid issuanceId, Money amount, PaymentCard card)
    {
        object body = new
        {
            cardNumber = card.Number,
            cardHolderName = card.HolderName,
            cardExpirationDate = card.Expiration,
            cardSecurityNumber = card.SecurityCode,
            price = new { amount = amount.Amount, currency = amount.Currency },
            ticketIssuanceId = issuanceId
        };

        ApiResult<object> result = await SendAsync<object>(HttpMethod.Post, "api/v1/purchases", body);
        for (int attempt = 1; attempt < 20 && result.Status == HttpStatusCode.NotFound; attempt++)
        {
            await Task.Delay(500);
            result = await SendAsync<object>(HttpMethod.Post, "api/v1/purchases", body);
        }

        return result;
    }

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body = null)
    {
        using HttpRequestMessage request = new(method, path);
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);

        try
        {
            using HttpResponseMessage response = await http.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                T? data = response.Content.Headers.ContentLength is 0 || response.StatusCode == HttpStatusCode.NoContent
                    ? default
                    : await response.Content.ReadFromJsonAsync<T>(Json);
                return new ApiResult<T>(response.StatusCode, data, null);
            }

            return new ApiResult<T>(response.StatusCode, default, await ReadErrorAsync(response));
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(exception, "Cinema API call {Method} {Path} failed", method, path);
            return new ApiResult<T>(HttpStatusCode.ServiceUnavailable, default,
                "Sisteme şu anda ulaşılamıyor. Lütfen biraz sonra tekrar deneyin.");
        }
    }

    /// <summary>The API answers errors as problem details, already in Turkish; validation errors list their fields.</summary>
    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized) return "Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.";

        try
        {
            using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            JsonElement root = document.RootElement;

            if (root.TryGetProperty("errors", out JsonElement errors) && errors.ValueKind == JsonValueKind.Object)
                return string.Join(" ", errors.EnumerateObject()
                    .SelectMany(field => field.Value.EnumerateArray().Select(message => message.GetString())));

            string? title = root.TryGetProperty("title", out JsonElement t) ? t.GetString() : null;
            string? detail = root.TryGetProperty("detail", out JsonElement d) ? d.GetString() : null;
            return !string.IsNullOrWhiteSpace(detail) && detail != title ? $"{title} {detail}".Trim() : title ?? "İşlem tamamlanamadı.";
        }
        catch (JsonException)
        {
            return "İşlem tamamlanamadı.";
        }
    }

    private sealed record IssuanceCreated(Guid CreatedTicketIssuanceId);

    private sealed record ReservationCreated(Guid ReservationId);
}
