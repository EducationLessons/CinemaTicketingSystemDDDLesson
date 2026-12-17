#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.Specifications;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.EventHandlers;

public class PurchaseCreatedIntegrationEventHandler(
    IUnitOfWork unitOfWork,
    ITicketIssuanceRepository ticketIssuanceRepository,
    IIntegrationEventOutbox outbox)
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

        if (ticketIssuance.Status == TicketIssuanceStatus.Cancelled)
            // The payment arrived after the issuance was cancelled (its seats may be somebody else's by now).
            // The tickets cannot be confirmed, so Purchases is told to give the money back.
            outbox.Enqueue(new PurchaseRejectedIntegrationEvent(message.PurchaseId, message.TicketIssuanceId,
                ErrorCodes.TicketIssuanceCancelled));
        else
            // TicketIssuance.Confirm is idempotent, so a redelivered message changes nothing.
            ticketIssuance.Confirm();

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
