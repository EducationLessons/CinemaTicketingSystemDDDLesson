#region

using CinemaTicketingSystem.Application.Contracts.Catalog.Movie;
using CinemaTicketingSystem.Presentation.API.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Catalog.Movie.Republish;

internal static class RepublishMoviesEndpoint
{
    /// <summary>
    ///     For a bounded context that subscribed to MovieCreatedIntegrationEvent after movies already existed:
    ///     Catalog publishes the event again for every movie, and the late subscriber builds its copies.
    /// </summary>
    public static RouteGroupBuilder RepublishMoviesGroupItemEndpoint(this RouteGroupBuilder group)
    {
        group.MapPost("/movies/republish",
                async ([FromServices] IMovieAppService movieAppService) =>
                    (await movieAppService.RepublishCreatedEventsAsync()).ToGenericResult())
            .WithName("RepublishMovies")
            .MapToApiVersion(1, 0);

        return group;
    }
}
