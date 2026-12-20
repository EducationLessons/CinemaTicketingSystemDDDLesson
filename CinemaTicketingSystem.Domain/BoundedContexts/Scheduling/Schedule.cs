#region

using CinemaTicketingSystem.SharedKernel;
using Ardalis.GuardClauses;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.IntegrationEvents;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;

public class Schedule : AggregateRoot<Guid>
{
    protected Schedule()
    {
    }

    public Schedule(Guid movieId, CinemaHallSnapshot hall, ShowTime showTime, Price price,
        ScreeningPeriod? screeningPeriod = null)
    {
        ScreeningPeriod = screeningPeriod ?? ScreeningPeriod.StartingToday();
        Guard.Against.Default(movieId);
        Guard.Against.Null(hall);
        ShowTime = Guard.Against.Null(showTime);

        TicketPrice = Guard.Against.Null(price).Copy();
        MovieId = movieId;
        HallId = hall.Id;
        Id = Guid.CreateVersion7();

        // Ticketing starts selling the seats of this show.
        AddIntegrationEvent(new MovieScheduledIntegrationEvent(Id, movieId, hall.Id, showTime.StartTime,
            showTime.EndTime, price.Amount, price.Currency, [.. hall.Seats.Codes],
            ScreeningPeriod.FirstScreeningDate, ScreeningPeriod.LastScreeningDate));
    }

    public Guid MovieId { get; private set; }
    public Guid HallId { get; }

    public Price TicketPrice { get; private set; } = null!;
    public ShowTime ShowTime { get; private set; } = null!;

    /// <summary>The days on which this show is screened.</summary>
    public ScreeningPeriod ScreeningPeriod { get; private set; } = null!;

    /// <summary>
    ///     Updates the showtime for this schedule and tells Ticketing, which sells seats against its own copy.
    /// </summary>
    public void UpdateShowTime(ShowTime newShowTime)
    {
        Guard.Against.Null(newShowTime);
        if (newShowTime.Equals(ShowTime)) return;

        ShowTime = newShowTime;
        AddIntegrationEvent(new MovieShowTimeChangedIntegrationEvent(Id, newShowTime.StartTime,
            newShowTime.EndTime));
    }

    /// <summary>
    ///     Checks if the scheduled movie has started
    /// </summary>
    public bool HasStarted()
    {
        TimeOnly currentTime = TimeOnly.FromDateTime(DomainClock.UtcNow);
        return ShowTime.HasStarted(currentTime);
    }

    /// <summary>
    ///     Checks if the scheduled movie has ended
    /// </summary>
    public bool HasEnded()
    {
        TimeOnly currentTime = TimeOnly.FromDateTime(DomainClock.UtcNow);
        return ShowTime.HasEnded(currentTime);
    }

    /// <summary>
    ///     Gets schedule information as a formatted string
    /// </summary>
    public string GetDisplayInfo()
    {
        return $"Hall {HallId} - {ShowTime.GetDisplayInfo()}";
    }

    /// <summary>
    ///     Validates if the schedule can be created for the given date
    /// </summary>
    public bool CanScheduleForDate(DateOnly scheduleDate)
    {
        // Basic validation - can be extended with business rules
        return scheduleDate >= DomainClock.Today;
    }

    /// <summary>
    ///     Checks if this schedule can be cancelled (not started yet)
    /// </summary>
    public bool CanBeCancelled()
    {
        return !HasStarted();
    }
}