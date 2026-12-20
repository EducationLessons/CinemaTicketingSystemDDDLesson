#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Purchases;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Purchase.IntegrationEventHandlers;

/// <summary>Keeps Purchases' own copy of what is waiting to be paid.</summary>
public abstract class TicketIssuanceCreatedIntegrationEventHandler(
    IGenericRepository<PaymentRequest> paymentRequestRepository,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<TicketIssuanceCreatedIntegrationEvent>
{
    public async Task HandleAsync(TicketIssuanceCreatedIntegrationEvent message,
        CancellationToken cancellationToken = default)
    {
        // A redelivered message must not create the payment request twice.
        if (await paymentRequestRepository.GetByIdAsync(message.TicketIssuanceId, cancellationToken) is not null)
            return;

        PaymentRequest paymentRequest = new PaymentRequest(message.TicketIssuanceId, PayerId.From(message.CustomerId),
            new Price(message.Amount, message.Currency), message.PaymentDueUtc);

        await paymentRequestRepository.AddAsync(paymentRequest, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

public class TicketIssuanceCancelledIntegrationEventHandler(
    IGenericRepository<PaymentRequest> paymentRequestRepository,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<TicketIssuanceCancelledIntegrationEvent>
{
    public async Task HandleAsync(TicketIssuanceCancelledIntegrationEvent message,
        CancellationToken cancellationToken = default)
    {
        PaymentRequest? paymentRequest =
            await paymentRequestRepository.GetByIdAsync(message.TicketIssuanceId, cancellationToken);
        if (paymentRequest is null) return;

        paymentRequest.Cancel();
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
///     Compensation: Ticketing could not confirm the tickets of a payment that was already taken, so the money
///     is returned and the purchase is marked as refunded.
/// </summary>
public class PurchaseRejectedIntegrationEventHandler(
    IGenericRepository<Domain.BoundedContexts.Purchases.Purchase> purchaseRepository,
    IPaymentGateway paymentGateway,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<PurchaseRejectedIntegrationEvent>
{
    public async Task HandleAsync(PurchaseRejectedIntegrationEvent message,
        CancellationToken cancellationToken = default)
    {
        Domain.BoundedContexts.Purchases.Purchase? purchase =
            await purchaseRepository.GetByIdAsync(message.PurchaseId, cancellationToken);

        // Idempotent: a redelivered message finds the purchase already refunded.
        if (purchase is null || purchase.Status == PurchaseStatus.Refunded) return;

        await paymentGateway.RefundAsync(purchase.PaymentReference, cancellationToken);
        purchase.Refund(message.Reason);

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
