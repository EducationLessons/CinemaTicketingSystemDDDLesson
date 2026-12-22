#region

using Asp.Versioning.Builder;
using CinemaTicketingSystem.Presentation.API.Ticketing.Reservation.Confirm;
using CinemaTicketingSystem.Presentation.API.Ticketing.Reservation.Reserve;
using CinemaTicketingSystem.Presentation.API.Ticketing.SeatHold.Cancel;
using CinemaTicketingSystem.Presentation.API.Ticketing.SeatHold.Confirm;
using CinemaTicketingSystem.Presentation.API.Ticketing.SeatHold.Create;
using CinemaTicketingSystem.Presentation.API.Ticketing.SeatHold.GetMine;
using CinemaTicketingSystem.Presentation.API.Ticketing.My;
using CinemaTicketingSystem.Presentation.API.Ticketing.Show.GetAll;
using CinemaTicketingSystem.Presentation.API.Ticketing.Show.GetSeats;
using CinemaTicketingSystem.Presentation.API.Ticketing.TicketIssuance.Create;
using CinemaTicketingSystem.Presentation.API.Ticketing.TicketIssuance.CreateFromReservation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Ticketing;

public static class TicketingEndpointExt
{
    public static void AddTicketingGroupEndpointExt(this WebApplication app, ApiVersionSet apiVersionSet)
    {
        app.MapGroup("api/v{version:apiVersion}/ticketing").WithTags("ticketing")
            .WithApiVersionSet(apiVersionSet)
            .GetBookableShowsGroupItemEndpoint()
            .GetShowSeatsGroupItemEndpoint()
            .MyTicketsGroupItemEndpoints()
            .ReserveSeatsGroupItemEndpoint()
            .ConfirmReservationGroupItemEndpoint()
            .PurchaseTicketsGroupItemEndpoint()
            .PurchaseTicketsFromReservationGroupItemEndpoint()
            .CreateSeatHoldGroupItemEndpoint()
            .GetMySeatHoldsGroupItemEndpoint()
            .CancelSeatHoldGroupItemEndpoint()
            .ConfirmSeatHoldGroupItemEndpoint().RequireAuthorization();
    }
}