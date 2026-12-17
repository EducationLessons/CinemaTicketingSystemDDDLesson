#region

using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.Entities;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Catalog;

public class Seat : Entity<Guid>
{
    protected Seat()
    {
    }

    // Constructor
    public Seat(SeatPosition seatPosition, SeatType type)
    {
        SeatPosition = seatPosition;
        Type = type;
        Id = Guid.CreateVersion7();
    }

    public SeatPosition SeatPosition { get; private set; } = null!;
    public SeatType Type { get; private set; }
    public bool IsAvailable { get; private set; } = true;

    public CinemaHall CinemaHall { get; protected set; } = null!;


    // Business behavior methods
    public void ChangeSeatType(SeatType newType)
    {
        Type = newType;
    }

    public void SetAvailability(bool isAvailable)
    {
        IsAvailable = isAvailable;
    }


    public bool IsAccessible()
    {
        return Type == SeatType.Accessible;
    }

    public bool IsVIP()
    {
        return Type == SeatType.VIP;
    }

    public bool IsRegular()
    {
        return Type == SeatType.Regular;
    }
}