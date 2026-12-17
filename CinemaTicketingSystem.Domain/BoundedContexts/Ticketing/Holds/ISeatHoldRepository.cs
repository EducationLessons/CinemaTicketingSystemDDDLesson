#region

using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;

public interface ISeatHoldRepository : IGenericRepository<SeatHold>
{
    /// <summary>Marks the customer's holds on the given seats of one screening for deletion.</summary>
    Task DeleteByCustomerAndSeatsAsync(Guid customerId, Guid scheduledMovieShowId, DateOnly screeningDate,
        IReadOnlyCollection<SeatPosition> seatPositions, CancellationToken cancellationToken = default);
}
