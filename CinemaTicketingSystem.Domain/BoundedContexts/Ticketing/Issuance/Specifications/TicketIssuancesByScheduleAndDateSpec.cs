#region

using CinemaTicketingSystem.Domain.Repositories;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.Specifications;

/// <summary>
///     Every ticket issuance of a screening that was not cancelled: the paid ones and the ones still waiting for
///     payment. Whether an issuance occupies a seat is decided by <see cref="TicketIssuance.OccupiesSeat" />.
/// </summary>
public sealed class TicketIssuancesByScheduleAndDateSpec : Specification<TicketIssuance>
{
    public TicketIssuancesByScheduleAndDateSpec(Guid scheduledMovieShowId, DateOnly screeningDate)
    {
        AddCriteria(x =>
            x.ScreeningDate == screeningDate &&
            x.ScheduledMovieShowId == scheduledMovieShowId &&
            x.Status != TicketIssuanceStatus.Cancelled);
    }
}

/// <summary>Unpaid ticket issuances whose payment time ran out before the given moment.</summary>
public sealed class PaymentOverdueTicketIssuancesSpec : Specification<TicketIssuance>
{
    public PaymentOverdueTicketIssuancesSpec(DateTime dueBeforeUtc)
    {
        AddCriteria(x =>
            x.Status == TicketIssuanceStatus.Created &&
            (x.PaymentDueUtc == null || x.PaymentDueUtc < dueBeforeUtc));
    }
}
