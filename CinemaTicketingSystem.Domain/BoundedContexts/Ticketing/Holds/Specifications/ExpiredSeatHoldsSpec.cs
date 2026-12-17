#region

using CinemaTicketingSystem.Domain.Repositories;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds.Specifications;

/// <summary>Seat holds whose time is up; they no longer block a seat and can be deleted.</summary>
public sealed class ExpiredSeatHoldsSpec : Specification<SeatHold>
{
    public ExpiredSeatHoldsSpec(DateTime utcNow)
    {
        AddCriteria(x => x.ExpiresAt == null || x.ExpiresAt < utcNow);
    }
}
