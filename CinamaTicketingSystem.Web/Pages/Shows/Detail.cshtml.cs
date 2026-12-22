using CinemaTicketingSystem.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Web.Pages.Shows;

public enum HoldState
{
    None,
    Pending,
    Confirmed
}

/// <summary>
///     The seat map of one screening, taken step by step so each step's events can be watched: hold the seats,
///     confirm the hold, then buy or reserve. A hold lasts a few minutes; the page counts them down.
/// </summary>
public class DetailModel(CinemaApiClient api) : AppPageModel
{
    public const int MaxSeats = 10;
    private const string Unknown = "İşlem tamamlanamadı.";

    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Date { get; set; }
    [BindProperty] public List<string> Seats { get; set; } = [];

    public ShowSummary? Show { get; private set; }
    public SeatMap? Map { get; private set; }
    public string? LoadError { get; private set; }

    /// <summary>The signed-in customer's live holds of this screening.</summary>
    public List<MySeatHold> Holds { get; private set; } = [];

    public HoldState HoldState => Holds.Count == 0 ? HoldState.None
        : Holds.All(hold => hold.IsConfirmed) ? HoldState.Confirmed
        : HoldState.Pending;

    /// <summary>The hold ends when its first seat does.</summary>
    public int SecondsLeft => Holds.Count == 0 ? 0 : Holds.Min(hold => hold.SecondsLeft);

    public HashSet<string> HeldSeatCodes => [.. Holds.Select(hold => hold.Code)];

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

        if (User.Identity?.IsAuthenticated == true)
        {
            ApiResult<List<MySeatHold>> holds = await api.GetMySeatHoldsAsync(Id, Date.Value);
            if (holds.IsUnauthorized) return await SessionExpiredAsync();
            Holds = holds.Data ?? [];
        }

        return Page();
    }

    /// <summary>Step 1: the chosen seats are held for this customer; earlier holds of this screening are dropped.</summary>
    public Task<IActionResult> OnPostHoldAsync()
    {
        return SignedInAsync(async date =>
        {
            List<Seat> seats = [.. Seats.Select(Seat.Parse).OfType<Seat>().Distinct()];
            if (seats.Count == 0) return Back("Lütfen en az bir koltuk seçin.");
            if (seats.Count > MaxSeats) return Back($"Tek seferde en fazla {MaxSeats} koltuk seçebilirsiniz.");

            await api.CancelHoldsAsync(Id, date);
            ApiResult<object> held = await api.HoldSeatsAsync(Id, date, seats);
            if (held.IsUnauthorized) return await SessionExpiredAsync();
            return Back(held.IsSuccess ? null : held.Error ?? Unknown);
        });
    }

    /// <summary>Step 2: the hold is confirmed and gets a fresh time limit.</summary>
    public Task<IActionResult> OnPostConfirmAsync()
    {
        return SignedInAsync(async date =>
        {
            ApiResult<object> confirmed = await api.ConfirmHoldAsync(Id, date);
            return Back(confirmed.IsSuccess ? null : confirmed.Error ?? Unknown);
        });
    }

    public Task<IActionResult> OnPostCancelAsync()
    {
        return SignedInAsync(async date =>
        {
            await api.CancelHoldsAsync(Id, date);
            return Back(null);
        });
    }

    /// <summary>Step 3a: tickets are issued from the confirmed hold and wait for payment.</summary>
    public Task<IActionResult> OnPostBuyAsync()
    {
        return SignedInAsync(async date =>
        {
            ApiResult<Guid> issued = await api.IssueTicketsAsync(Id, date);
            if (!issued.IsSuccess) return Back(issued.Error ?? Unknown);

            return RedirectToPage("/Checkout", new { id = issued.Data });
        });
    }

    /// <summary>Step 3b: a reservation is made from the confirmed hold and confirmed.</summary>
    public Task<IActionResult> OnPostReserveAsync()
    {
        return SignedInAsync(async date =>
        {
            ApiResult<Guid> reserved = await api.ReserveAsync(Id, date);
            if (!reserved.IsSuccess) return Back(reserved.Error ?? Unknown);

            ApiResult<object> confirmed = await api.ConfirmReservationAsync(reserved.Data);
            if (!confirmed.IsSuccess) return Back(confirmed.Error ?? Unknown);

            SuccessMessage = "Rezervasyonunuz onaylandı. Seans başlamadan 4 saat öncesine kadar satın alabilirsiniz.";
            return RedirectToPage("/My/Reservations");
        });
    }

    private async Task<IActionResult> SignedInAsync(Func<DateOnly, Task<IActionResult>> step)
    {
        if (User.Identity?.IsAuthenticated != true)
            return Challenge(new AuthenticationProperties
            {
                RedirectUri = Url.Page("/Shows/Detail", new { id = Id, date = Date?.ToString("yyyy-MM-dd") })
            });

        if (Date is null) return Back("Lütfen bir gösterim günü seçin.");
        return await step(Date.Value);
    }

    private RedirectToPageResult Back(string? error)
    {
        if (error is not null) ErrorMessage = error;
        return RedirectToPage("/Shows/Detail", new { id = Id, date = Date?.ToString("yyyy-MM-dd") });
    }
}
