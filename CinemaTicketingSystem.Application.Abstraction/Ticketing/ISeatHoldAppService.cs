#region

#endregion

namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

public interface ISeatHoldAppService
{
    Task<AppResult> CreateAsync(CreateSeatHoldRequest request);
    Task<AppResult> Cancel(CancelSeatHoldRequest request);
    Task<AppResult> ConfirmAsync(ConfirmSeatHoldRequest request);

    /// <summary>The signed-in customer's live holds of one screening, ordered by row, then number.</summary>
    Task<AppResult<List<MySeatHoldDto>>> GetMineAsync(Guid scheduledMovieShowId, DateOnly screeningDate);
}