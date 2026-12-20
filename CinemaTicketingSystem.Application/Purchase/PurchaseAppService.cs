#region

using System.Net;
using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Purchase;
using CinemaTicketingSystem.Domain.BoundedContexts.Purchases;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Purchase;

public class PurchaseAppService(
    AppDependencyService appDependencyService,
    IGenericRepository<PaymentRequest> paymentRequestRepository,
    IGenericRepository<Domain.BoundedContexts.Purchases.Purchase> purchaseRepository,
    IPaymentGateway paymentGateway)
    : IScopedDependency, IPurchaseAppService
{
    public async Task<AppResult> Create(CreatePurchaseRequest request)
    {
        PayerId payerId = PayerId.From(appDependencyService.UserContext.UserId);

        // Purchases checks the payment against its own copy; Ticketing is not asked.
        PaymentRequest? paymentRequest = await paymentRequestRepository.GetByIdAsync(request.TicketIssuanceId);

        if (paymentRequest is null || !paymentRequest.IsOwedBy(payerId))
            return appDependencyService.LocalizeError.Error(ErrorCodes.TicketIssuanceNotFound,
                HttpStatusCode.NotFound);

        DomainResult payable =
            paymentRequest.EnsurePayable(new Price(request.Price.Amount, request.Price.Currency));

        if (!payable.IsSuccess)
            return appDependencyService.LocalizeError.Error(payable.Error!, payable.ErrorData,
                payable.Error == ErrorCodes.PurchasePriceMismatch
                    ? HttpStatusCode.BadRequest
                    : HttpStatusCode.Conflict);

        // The card goes to the payment provider and nowhere else.
        PaymentResult payment = await paymentGateway.ChargeAsync(
            new PaymentCard(request.CardNumber, request.CardHolderName, request.CardExpirationDate,
                request.CardSecurityNumber),
            paymentRequest.AmountDue.Amount, paymentRequest.AmountDue.Currency);

        // Nothing is recorded for a refused card: the tickets keep waiting for payment and can be paid with
        // another card until the payment window closes.
        if (!payment.IsApproved)
            return appDependencyService.LocalizeError.Error(
                payment.IsInsufficientFunds ? ErrorCodes.PaymentInsufficientFunds : ErrorCodes.PaymentDeclined,
                HttpStatusCode.PaymentRequired);

        Domain.BoundedContexts.Purchases.Purchase purchase = new(payerId, paymentRequest.AmountDue,
            paymentRequest.Id, payment.PaymentReference!);
        paymentRequest.MarkPaid();

        await purchaseRepository.AddAsync(purchase);

        try
        {
            await appDependencyService.UnitOfWork.SaveChangesAsync();
        }
        catch (UniqueConstraintViolationException)
        {
            // A second payment for the same tickets got through at the same moment; one purchase per issuance
            // is enforced by a unique index. This charge is returned.
            await paymentGateway.RefundAsync(payment.PaymentReference!);
            return appDependencyService.LocalizeError.Error(ErrorCodes.TicketIssuanceAlreadyPaid,
                HttpStatusCode.Conflict);
        }

        return AppResult.SuccessAsNoContent();
    }
}
