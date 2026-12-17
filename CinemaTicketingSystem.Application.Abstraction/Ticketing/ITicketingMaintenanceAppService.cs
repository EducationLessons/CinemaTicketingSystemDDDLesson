namespace CinemaTicketingSystem.Application.Contracts.Ticketing;

public record TicketingMaintenanceResult(int ExpiredReservations, int DeletedSeatHolds);

/// <summary>Time-driven housekeeping of the Ticketing context; called by a background job.</summary>
public interface ITicketingMaintenanceAppService
{
    /// <summary>Expires confirmed reservations whose time is up and deletes seat holds that have expired.</summary>
    Task<TicketingMaintenanceResult> ExpireOverdueAsync(CancellationToken cancellationToken = default);
}
