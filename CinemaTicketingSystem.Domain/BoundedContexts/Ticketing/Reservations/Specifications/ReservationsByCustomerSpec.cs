namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations.Specifications;

/// <summary>Every reservation of one customer, the latest screening first.</summary>
public sealed class ReservationsByCustomerSpec : Repositories.Specification<Reservation>
{
    public ReservationsByCustomerSpec(Guid customerId)
    {
        AddCriteria(x => x.CustomerId == customerId);
        AddOrderByDescending(x => x.ScreeningDate);
    }
}
