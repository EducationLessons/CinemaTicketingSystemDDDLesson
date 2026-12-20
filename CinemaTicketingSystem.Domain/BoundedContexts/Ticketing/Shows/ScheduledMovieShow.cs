using System.Globalization;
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
        Price ticketPrice, SeatLayout hallSeats, DateOnly firstScreeningDate, DateOnly lastScreeningDate)
    {
        FirstScreeningDate = firstScreeningDate;
        LastScreeningDate = lastScreeningDate;
        Id = Guard.Against.Default(scheduleId);
        MovieId = Guard.Against.Default(movieId);
        HallId = Guard.Against.Default(hallId);
        StartTime = startTime;
        EndTime = endTime;
        TicketPrice = Guard.Against.Null(ticketPrice).Copy();
        HallSeats = Guard.Against.Null(hallSeats);
    }

    public Guid MovieId { get; private set; }
    public Guid HallId { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public Price TicketPrice { get; private set; } = null!;
    public SeatLayout HallSeats { get; private set; } = SeatLayout.Empty;

    /// <summary>The show is screened once a day from the first to the last screening date.</summary>
    public DateOnly FirstScreeningDate { get; private set; }

    public DateOnly LastScreeningDate { get; private set; }

    public int HallSeatCount => HallSeats.Count;

    /// <summary>Scheduling moved the show to another time of day; the copy follows.</summary>
    public void ChangeShowTime(TimeOnly startTime, TimeOnly endTime)
    {
        StartTime = startTime;
        EndTime = endTime;
    }

    /// <summary>
    ///     A seat can be taken only for a screening that exists and has not started: the day must be one of the
    ///     show's screening days and its start must still be ahead.
    /// </summary>
    public DomainResult EnsureCanBeBooked(DateOnly screeningDate)
    {
        if (screeningDate < FirstScreeningDate || screeningDate > LastScreeningDate)
            return DomainResult.Failure(ErrorCodes.ScreeningDateOutOfRange,
                FirstScreeningDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), LastScreeningDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return screeningDate.ToDateTime(StartTime) <= DomainClock.UtcNow
            ? DomainResult.Failure(ErrorCodes.ScreeningDatePassed)
            : DomainResult.Success();
    }

    /// <summary>Every requested seat must be a seat of the hall this show plays in.</summary>
    public DomainResult EnsureSeatsExist(IEnumerable<SeatPosition> seats)
    {
        SeatPosition? unknownSeat = seats.FirstOrDefault(seat => !HallSeats.Contains(seat));

        return unknownSeat is null
            ? DomainResult.Success()
            : DomainResult.Failure(ErrorCodes.SeatNotInHall, unknownSeat.Row, unknownSeat.Number);
    }
}
