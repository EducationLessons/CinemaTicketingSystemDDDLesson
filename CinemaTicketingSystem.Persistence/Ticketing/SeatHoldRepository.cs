#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Ticketing;

public class SeatHoldRepository(AppDbContext context) : GenericRepository<SeatHold>(context), ISeatHoldRepository
{
    public async Task DeleteByCustomerAndSeatsAsync(Guid customerId, Guid scheduledMovieShowId,
        DateOnly screeningDate, IReadOnlyCollection<SeatPosition> seatPositions,
        CancellationToken cancellationToken = default)
    {
        CustomerId customerIdValue = new(customerId);

        List<SeatHold> holdsOfScreening = await _context.SeatHolds
            .Where(x => x.CustomerId == customerIdValue &&
                        x.ScheduledMovieShowId == scheduledMovieShowId &&
                        x.ScreeningDate == screeningDate)
            .ToListAsync(cancellationToken);

        _context.SeatHolds.RemoveRange(holdsOfScreening.Where(hold => seatPositions.Contains(hold.SeatPosition)));
    }
}
