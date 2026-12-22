#region

using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Presentation.API.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Ticketing.SeatHold.GetMine;

public static class GetMySeatHoldsEndpoint
{
    /// <summary>The signed-in customer's live holds of one screening, with the seconds each one has left.</summary>
    public static RouteGroupBuilder GetMySeatHoldsGroupItemEndpoint(this RouteGroupBuilder group)
    {
        group.MapGet("/seatholds/mine",
                async (Guid scheduledMovieShowId, DateOnly screeningDate,
                        [FromServices] ISeatHoldAppService seatHoldAppService) =>
                    (await seatHoldAppService.GetMineAsync(scheduledMovieShowId, screeningDate)).ToGenericResult())
            .WithName("GetMySeatHolds")
            .MapToApiVersion(1, 0);

        return group;
    }
}
