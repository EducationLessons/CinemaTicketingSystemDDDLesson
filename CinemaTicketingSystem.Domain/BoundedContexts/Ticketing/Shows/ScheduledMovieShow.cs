#region

using Ardalis.GuardClauses;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;

/// <summary>
///     Ticketing's own copy of a show that Scheduling put on the programme: when it starts, what a ticket costs and
///     which seats the hall has. It arrives through an integration event, so Ticketing can hold, reserve and sell
///     seats without calling another bounded context. Its id is the id of the schedule.
/// </summary>
public class ScheduledMovieShow : AggregateRoot<Guid>
{
    protected ScheduledMovieShow()
    {
    }

    public ScheduledMovieShow(Guid scheduleId, Guid movieId, Guid hallId, TimeOnly startTime, TimeOnly endTime,
        Price ticketPrice, SeatLayout hallSeats)
    {
        Id = Guard.Against.Default(scheduleId, nameof(scheduleId));
        MovieId = Guard.Against.Default(movieId, nameof(movieId));
        HallId = Guard.Against.Default(hallId, nameof(hallId));
        StartTime = startTime;
        EndTime = endTime;
        TicketPrice = Guard.Against.Null(ticketPrice, nameof(ticketPrice));
        HallSeats = Guard.Against.Null(hallSeats, nameof(hallSeats));
    }

    public Guid MovieId { get; private set; }
    public Guid HallId { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public Price TicketPrice { get; private set; } = null!;
    public SeatLayout HallSeats { get; private set; } = SeatLayout.Empty;

    public int HallSeatCount => HallSeats.Count;

    /// <summary>Every requested seat must be a seat of the hall this show plays in.</summary>
    public DomainResult EnsureSeatsExist(IEnumerable<SeatPosition> seats)
    {
        SeatPosition? unknownSeat = seats.FirstOrDefault(seat => !HallSeats.Contains(seat));

        return unknownSeat is null
            ? DomainResult.Success()
            : DomainResult.Failure(ErrorCodes.SeatNotInHall, unknownSeat.Row, unknownSeat.Number);
    }
}
