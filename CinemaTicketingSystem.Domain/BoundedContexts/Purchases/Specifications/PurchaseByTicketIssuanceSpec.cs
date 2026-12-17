#region

using CinemaTicketingSystem.Domain.Repositories;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Purchases.Specifications;

public sealed class PurchaseByTicketIssuanceSpec : Specification<Purchase>
{
    public PurchaseByTicketIssuanceSpec(Guid ticketIssuanceId)
    {
        AddCriteria(x => x.TicketIssuanceId == ticketIssuanceId);
    }
}
