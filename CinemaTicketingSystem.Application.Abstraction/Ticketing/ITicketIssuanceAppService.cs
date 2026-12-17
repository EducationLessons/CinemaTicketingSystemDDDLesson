namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

public interface ITicketIssuanceAppService
{
    Task<AppResult<CreateTicketIssuanceResponse>> Create(CreateTicketIssuanceRequest request);

    Task<AppResult<CreateTicketIssuanceResponse>> CreateFromReservation(Guid reservationId);
}
