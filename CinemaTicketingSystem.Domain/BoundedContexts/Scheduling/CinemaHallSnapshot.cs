#region

using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;

public class CinemaHallSnapshot : AggregateRoot<Guid>
{
    protected CinemaHallSnapshot()
    {
    }


    public CinemaHallSnapshot(Guid cinemaHallId, short seatCount, ScreeningTechnology supportedTechnologies,
        SeatLayout? seats = null)
    {
        if (cinemaHallId == Guid.Empty)
            throw new ArgumentException("Cinema hall ID cannot be empty", nameof(cinemaHallId));
        if (seatCount <= 0) throw new ArgumentOutOfRangeException(nameof(seatCount), "Seat count must be positive");


        Id = cinemaHallId;
        SeatCount = seatCount;
        SupportedTechnologies = supportedTechnologies;
        Seats = seats ?? SeatLayout.Empty;
    }


    public ScreeningTechnology SupportedTechnologies { get; private set; } = ScreeningTechnology.Standard;


    public short SeatCount { get; private set; }

    /// <summary>The hall's seats, copied from Catalog and handed on to Ticketing with every scheduled show.</summary>
    public SeatLayout Seats { get; private set; } = SeatLayout.Empty;

    /// <summary>
    ///     Changes with every change of this hall's programme. It is a concurrency token: two requests that
    ///     schedule a show for the same hall at the same moment cannot both succeed, so the overlap check of one
    ///     can never miss the show the other is adding.
    /// </summary>
    public int ProgramVersion { get; private set; }

    public void RegisterProgramChange()
    {
        ProgramVersion++;
    }
}