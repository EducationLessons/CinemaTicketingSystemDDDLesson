using CinemaTicketingSystem.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Web.Pages.Shows;

/// <summary>The seat map of one screening, and the two ways to take seats: buy now or reserve.</summary>
public class DetailModel(CinemaApiClient api) : AppPageModel
{
    public const int MaxSeats = 10;

    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Date { get; set; }
    [BindProperty] public List<string> Seats { get; set; } = [];

    public ShowSummary? Show { get; private set; }
    public SeatMap? Map { get; private set; }
    public string? LoadError { get; private set; }

    public IEnumerable<IGrouping<string, ShowSeat>> Rows =>
        (Map?.Seats ?? []).GroupBy(seat => seat.Row).OrderBy(row => row.Key, StringComparer.Ordinal);

    public async Task<IActionResult> OnGetAsync()
    {
        ApiResult<List<ShowSummary>> shows = await api.GetShowsAsync();
        Show = shows.Data?.FirstOrDefault(show => show.ScheduledMovieShowId == Id);
        if (Show is null)
        {
            LoadError = shows.IsSuccess ? "Bu seans artık satışta değil." : shows.Error;
            return Page();
        }

        if (Date is null || Date < Show.FirstBookableDate || Date > Show.LastScreeningDate)
            Date = Show.FirstBookableDate;

        ApiResult<SeatMap> map = await api.GetSeatMapAsync(Id, Date.Value);
        if (map.IsSuccess) Map = map.Data;
        else LoadError = map.Error;

        return Page();
    }

    public Task<IActionResult> OnPostBuyAsync()
    {
        return TakeSeatsAsync(async date =>
        {
            ApiResult<Guid> issued = await api.IssueTicketsAsync(Id, date);
            if (!issued.IsSuccess) return Failed(issued.Error);

            return RedirectToPage("/Checkout", new { id = issued.Data });
        });
    }

    public Task<IActionResult> OnPostReserveAsync()
    {
        return TakeSeatsAsync(async date =>
        {
            ApiResult<Guid> reserved = await api.ReserveAsync(Id, date);
            if (!reserved.IsSuccess) return Failed(reserved.Error);

            ApiResult<object> confirmed = await api.ConfirmReservationAsync(reserved.Data);
            if (!confirmed.IsSuccess) return Failed(confirmed.Error);

            SuccessMessage = "Rezervasyonunuz onaylandı. Seans başlamadan 4 saat öncesine kadar satın alabilirsiniz.";
            return RedirectToPage("/My/Reservations");
        });
    }

    /// <summary>
    ///     Both ways start the same: the customer's earlier holds of this screening are dropped, the chosen seats
    ///     are held and the hold is confirmed. Tickets and reservations are made from the confirmed holds.
    /// </summary>
    private async Task<IActionResult> TakeSeatsAsync(Func<DateOnly, Task<IActionResult>> complete)
    {
        if (User.Identity?.IsAuthenticated != true)
            return Challenge(new Microsoft.AspNetCore.Authentication.AuthenticationProperties
            {
                RedirectUri = Url.Page("/Shows/Detail", new { id = Id, date = Date?.ToString("yyyy-MM-dd") })
            });

        List<Seat> seats = [.. Seats.Select(Seat.Parse).OfType<Seat>().Distinct()];
        if (Date is null || seats.Count == 0) return Failed("Lütfen en az bir koltuk seçin.");
        if (seats.Count > MaxSeats) return Failed($"Tek seferde en fazla {MaxSeats} koltuk seçebilirsiniz.");

        DateOnly date = Date.Value;
        await api.CancelHoldsAsync(Id, date);

        ApiResult<object> held = await api.HoldSeatsAsync(Id, date, seats);
        if (held.IsUnauthorized) return await SessionExpiredAsync();
        if (!held.IsSuccess) return Failed(held.Error);

        ApiResult<object> confirmed = await api.ConfirmHoldAsync(Id, date);
        if (!confirmed.IsSuccess)
        {
            await api.CancelHoldsAsync(Id, date);
            return Failed(confirmed.Error);
        }

        IActionResult result = await complete(date);
        if (result is RedirectToPageResult { PageName: "/Shows/Detail" }) await api.CancelHoldsAsync(Id, date);
        return result;
    }

    private RedirectToPageResult Failed(string? message)
    {
        ErrorMessage = message ?? "İşlem tamamlanamadı.";
        return RedirectToPage("/Shows/Detail", new { id = Id, date = Date?.ToString("yyyy-MM-dd") });
    }
}
