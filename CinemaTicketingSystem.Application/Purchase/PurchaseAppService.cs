#region

using System.Net;
using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Purchase;
using CinemaTicketingSystem.Application.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Purchases;
using CinemaTicketingSystem.Domain.BoundedContexts.Purchases.Specifications;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Application.Purchase;

public class PurchaseAppService(
    AppDependencyService appDependencyService,
    ITicketIssuanceQueryService ticketIssuanceQueryService,
    IGenericRepository<Domain.BoundedContexts.Purchases.Purchase> purchaseRepository)
    : IScopedDependency, IPurchaseAppService
{
    public async Task<AppResult> Create(CreatePurchaseRequest request)
    {
        Guid userId = appDependencyService.UserContext.UserId;

        // The issuance must exist and belong to the payer.
        TicketIssuancePaymentInfo? issuance =
            await ticketIssuanceQueryService.GetPaymentInfo(userId, request.TicketIssuanceId);

        if (issuance is null)
            return appDependencyService.LocalizeError.Error(ErrorCodes.TicketIssuanceNotFound,
                HttpStatusCode.NotFound);

        // Paid means: the issuance is confirmed, or a purchase exists whose confirmation is still on its way.
        if (issuance.IsPaid ||
            await purchaseRepository.AnyAsync(new PurchaseByTicketIssuanceSpec(request.TicketIssuanceId)))
            return appDependencyService.LocalizeError.Error(ErrorCodes.TicketIssuanceAlreadyPaid,
                HttpStatusCode.Conflict);

        // The amount is owned by Ticketing; what the client sends is only checked against it.
        Price amountDue = new(issuance.Amount, issuance.Currency);
        Price amountOffered = new(request.Price.Amount, request.Price.Currency);

        if (amountOffered != amountDue)
            return appDependencyService.LocalizeError.Error(ErrorCodes.PurchasePriceMismatch,
                [amountOffered.Amount, amountOffered.Currency, amountDue.Amount, amountDue.Currency]);

        Domain.BoundedContexts.Purchases.Purchase purchase = new(PayerId.From(userId), amountDue,
            request.TicketIssuanceId);

        await purchaseRepository.AddAsync(purchase);
        await appDependencyService.UnitOfWork.SaveChangesAsync();
        return AppResult.SuccessAsNoContent();
    }
}
