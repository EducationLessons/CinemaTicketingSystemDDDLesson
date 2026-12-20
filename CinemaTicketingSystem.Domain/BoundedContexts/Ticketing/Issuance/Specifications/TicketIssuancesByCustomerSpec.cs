namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.Specifications;

/// <summary>Every ticket issuance of one customer, the latest screening first.</summary>
public sealed class TicketIssuancesByCustomerSpec : Repositories.Specification<TicketIssuance>
{
    public TicketIssuancesByCustomerSpec(Guid customerId)
    {
        AddCriteria(x => x.CustomerId == customerId);
        AddOrderByDescending(x => x.ScreeningDate);
    }
}
