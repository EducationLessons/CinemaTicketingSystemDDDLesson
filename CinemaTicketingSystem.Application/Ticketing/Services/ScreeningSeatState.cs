#region

using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds.Specifications;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.Specifications;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations.Specifications;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.Repositories;

#endregion

namespace CinemaTicketingSystem.Application.Ticketing.Services;

/// <summary>Everything that can occupy a seat of one screening: holds, sold tickets and confirmed reservations.</summary>
public record ScreeningSeatState(
    List<SeatHold> SeatHolds,
    List<TicketIssuance> ConfirmedIssuances,
    List<Reservation> ConfirmedReservations);

/// <summary>Loads the aggregates the seat availability rule needs; the rule itself is in the domain service.</summary>
public class ScreeningSeatStateReader(
    IGenericRepository<ScheduledMovieShow> scheduledMovieShowRepository,
    ISeatHoldRepository seatHoldRepository,
    ITicketIssuanceRepository ticketIssuanceRepository,
    IReservationRepository reservationRepository) : IScopedDependency
{
    /// <summary>Null until Scheduling's MovieScheduledIntegrationEvent for this show has been consumed.</summary>
    public Task<ScheduledMovieShow?> FindShowAsync(Guid scheduledMovieShowId)
    {
        return scheduledMovieShowRepository.GetByIdAsync(scheduledMovieShowId);
    }

    public async Task<ScreeningSeatState> LoadAsync(Guid scheduledMovieShowId, DateOnly screeningDate)
    {
        return new ScreeningSeatState(
            await seatHoldRepository.ListAsync(new SeatHoldsByScheduleAndDateSpec(scheduledMovieShowId,
                screeningDate)),
            await ticketIssuanceRepository.ListAsync(
                new ConfirmedTicketIssuanceByScheduleAndDateSpec(scheduledMovieShowId, screeningDate)),
            await reservationRepository.ListAsync(
                new ConfirmedReservationsByScheduleAndDateSpec(scheduledMovieShowId, screeningDate)));
    }
}
