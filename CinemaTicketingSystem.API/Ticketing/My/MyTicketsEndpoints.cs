#region

using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Presentation.API.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Ticketing.My;

public static class MyTicketsEndpoints
{
    public static RouteGroupBuilder MyTicketsGroupItemEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/my/issuances",
                async ([FromServices] IMyTicketsAppService myTicketsAppService) =>
                    (await myTicketsAppService.GetIssuances()).ToGenericResult())
            .WithName("GetMyTicketIssuances")
            .MapToApiVersion(1, 0);

        group.MapGet("/my/reservations",
                async ([FromServices] IMyTicketsAppService myTicketsAppService) =>
                    (await myTicketsAppService.GetReservations()).ToGenericResult())
            .WithName("GetMyReservations")
            .MapToApiVersion(1, 0);

        return group;
    }
}
