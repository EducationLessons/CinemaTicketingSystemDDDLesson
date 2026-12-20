#region

using CinemaTicketingSystem.Application.Contracts.Schedule;
using CinemaTicketingSystem.Presentation.API.Extensions;
using CinemaTicketingSystem.Presentation.API.Filters;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Schedule.UpdateShowTime;

public static class UpdateShowTimeEndpoint
{
    public static RouteGroupBuilder UpdateShowTimeGroupItemEndpoint(this RouteGroupBuilder group)
    {
        group.MapPut("/{scheduleId:guid}/show-time",
                async (Guid scheduleId, UpdateShowTimeRequest request,
                        [FromServices] IScheduleAppService scheduleAppService) =>
                    (await scheduleAppService.UpdateShowTime(scheduleId, request)).ToGenericResult())
            .WithName("UpdateShowTime")
            .MapToApiVersion(1, 0)
            .AddEndpointFilter<ValidationFilter<UpdateShowTimeRequest>>();

        return group;
    }
}
