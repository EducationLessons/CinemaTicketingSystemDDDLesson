#region

using CinemaTicketingSystem.SharedKernel.Entities;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;

public class ReservationSeat : Entity<Guid>
{
    public ReservationSeat(SeatPosition seatPosition)
    {
        Id = Guid.CreateVersion7();
        // A copy: the caller's instance may already belong to another entity (e.g. the seat hold).
        SeatPosition = new SeatPosition(seatPosition.Row, seatPosition.Number);
    }

    protected ReservationSeat()
    {
    }

    public SeatPosition SeatPosition { get; } = null!;

    public Reservation Reservation { get; protected set; } = null!;

    public string GetSeatInfo()
    {
        return $"Seat: {SeatPosition}";
    }
}