#region

using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Presentation.API.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Ticketing.Show.GetSeats;

public static class GetShowSeatsEndpoint
{
    public static RouteGroupBuilder GetShowSeatsGroupItemEndpoint(this RouteGroupBuilder group)
    {
        group.MapGet("/shows/{scheduledMovieShowId:guid}/seats",
                async (Guid scheduledMovieShowId, [FromQuery] DateOnly screeningDate,
                        [FromServices] IShowSeatsAppService showSeatsAppService) =>
                    (await showSeatsAppService.GetSeats(scheduledMovieShowId, screeningDate)).ToGenericResult())
            .WithName("GetShowSeats")
            .MapToApiVersion(1, 0)
            // The seat map is shown before the customer signs in; taking a seat needs an account.
            .AllowAnonymous();

        return group;
    }
}
