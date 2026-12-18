#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Purchases.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.Specifications;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.EventHandlers;

public class PurchaseCreatedIntegrationEventHandler(
    IUnitOfWork unitOfWork,
    ITicketIssuanceRepository ticketIssuanceRepository)
    : IIntegrationEventHandler<PurchaseCreatedIntegrationEvent>
{
    public async Task HandleAsync(PurchaseCreatedIntegrationEvent message,
        CancellationToken cancellationToken = default)
    {
        TicketIssuance ticketIssuance = await ticketIssuanceRepository.FirstOrDefaultAsync(
                                            new TicketIssuanceByCustomerAndIdSpec(message.PayerId,
                                                message.TicketIssuanceId), cancellationToken)
                                        ?? throw new InvalidOperationException(
                                            $"Ticket issuance {message.TicketIssuanceId} of purchase {message.PurchaseId} was not found.");

        // Confirms the tickets, or, when the issuance was cancelled meanwhile, raises PurchaseRejectedIntegrationEvent
        // so Purchases gives the money back. Confirm is idempotent, so a redelivered message changes nothing.
        ticketIssuance.ConfirmPayment(message.PurchaseId);

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
