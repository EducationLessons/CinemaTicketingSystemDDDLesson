namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

public record TicketingMaintenanceResult(int ExpiredReservations, int DeletedSeatHolds, int CancelledTicketIssuances);

/// <summary>Time-driven housekeeping of the Ticketing context; called by a background job.</summary>
public interface ITicketingMaintenanceAppService
{
    /// <summary>Expires confirmed reservations whose time is up, deletes expired seat holds and cancels ticket
    ///     issuances that were not paid in time.</summary>
    Task<TicketingMaintenanceResult> ExpireOverdueAsync(CancellationToken cancellationToken = default);
}
