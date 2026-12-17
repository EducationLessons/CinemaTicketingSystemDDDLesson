#region

using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds.Specifications;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations.Specifications;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing;

public class TicketingMaintenanceAppService(
    IReservationRepository reservationRepository,
    ISeatHoldRepository seatHoldRepository,
    IUnitOfWork unitOfWork) : IScopedDependency, ITicketingMaintenanceAppService
{
    public async Task<TicketingMaintenanceResult> ExpireOverdueAsync(CancellationToken cancellationToken = default)
    {
        DateTime utcNow = DomainClock.UtcNow;

        List<Reservation> overdueReservations = await reservationRepository.ListAsync(
            new OverdueConfirmedReservationsSpec(utcNow), cancellationToken);
        foreach (Reservation reservation in overdueReservations) reservation.Expire();

        List<SeatHold> expiredHolds =
            await seatHoldRepository.ListAsync(new ExpiredSeatHoldsSpec(utcNow), cancellationToken);
        await seatHoldRepository.DeleteRangeAsync(expiredHolds, cancellationToken);

        if (overdueReservations.Count > 0 || expiredHolds.Count > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return new TicketingMaintenanceResult(overdueReservations.Count, expiredHolds.Count);
    }
}
