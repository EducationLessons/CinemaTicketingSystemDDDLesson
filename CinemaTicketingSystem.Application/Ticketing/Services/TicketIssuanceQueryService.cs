#region

using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.Specifications;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.Services;

/// <summary>What Purchases needs to know about a ticket issuance before it takes a payment.</summary>
public record TicketIssuancePaymentInfo(Guid TicketIssuanceId, decimal Amount, string Currency, bool IsPaid);

public interface ITicketIssuanceQueryService
{
    /// <summary>Returns null when the issuance does not exist or belongs to another customer.</summary>
    Task<TicketIssuancePaymentInfo?> GetPaymentInfo(Guid customerId, Guid ticketIssuanceId);
}

public class TicketIssuanceQueryService(ITicketIssuanceRepository ticketIssuanceRepository)
    : ITicketIssuanceQueryService, IScopedDependency
{
    public async Task<TicketIssuancePaymentInfo?> GetPaymentInfo(Guid customerId, Guid ticketIssuanceId)
    {
        TicketIssuance? issuance = await ticketIssuanceRepository.FirstOrDefaultAsync(
            new TicketIssuanceByCustomerAndIdSpec(customerId, ticketIssuanceId));

        return issuance is null
            ? null
            : new TicketIssuancePaymentInfo(issuance.Id, issuance.TotalPrice.Amount, issuance.TotalPrice.Currency,
                issuance.IsConfirmed());
    }
}
