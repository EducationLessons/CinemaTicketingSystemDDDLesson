#region

using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Presentation.API.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Ticketing.Show.GetAll;

public static class GetBookableShowsEndpoint
{
    public static RouteGroupBuilder GetBookableShowsGroupItemEndpoint(this RouteGroupBuilder group)
    {
        group.MapGet("/shows",
                async ([FromServices] IShowsAppService showsAppService) =>
                    (await showsAppService.GetBookableShows()).ToGenericResult())
            .WithName("GetBookableShows")
            .MapToApiVersion(1, 0)
            // Browsing the programme needs no account.
            .AllowAnonymous();

        return group;
    }
}
