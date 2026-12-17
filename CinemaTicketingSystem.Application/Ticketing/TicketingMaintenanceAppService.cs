#region

using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds.Specifications;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.Specifications;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations.Specifications;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing;

public class TicketingMaintenanceAppService(
    IReservationRepository reservationRepository,
    ISeatHoldRepository seatHoldRepository,
    ITicketIssuanceRepository ticketIssuanceRepository,
    IUnitOfWork unitOfWork) : IScopedDependency, ITicketingMaintenanceAppService
{
    private static readonly TimeSpan PaymentGracePeriod = TimeSpan.FromMinutes(1);

    public async Task<TicketingMaintenanceResult> ExpireOverdueAsync(CancellationToken cancellationToken = default)
    {
        DateTime utcNow = DomainClock.UtcNow;

        List<Reservation> overdueReservations = await reservationRepository.ListAsync(
            new OverdueConfirmedReservationsSpec(utcNow), cancellationToken);
        foreach (Reservation reservation in overdueReservations) reservation.Expire();

        List<SeatHold> expiredHolds =
            await seatHoldRepository.ListAsync(new ExpiredSeatHoldsSpec(utcNow), cancellationToken);
        await seatHoldRepository.DeleteRangeAsync(expiredHolds, cancellationToken);

        // The grace period leaves room for a payment that was accepted in the last second of the window
        // and whose confirmation is still on its way through RabbitMQ.
        List<TicketIssuance> unpaidIssuances = await ticketIssuanceRepository.ListAsync(
            new PaymentOverdueTicketIssuancesSpec(utcNow - PaymentGracePeriod), cancellationToken);
        foreach (TicketIssuance issuance in unpaidIssuances) issuance.Cancel();

        if (overdueReservations.Count > 0 || expiredHolds.Count > 0 || unpaidIssuances.Count > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return new TicketingMaintenanceResult(overdueReservations.Count, expiredHolds.Count, unpaidIssuances.Count);
    }
}
