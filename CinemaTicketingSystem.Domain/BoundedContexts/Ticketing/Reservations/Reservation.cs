#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations.DomainEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.Exceptions;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;

public class Reservation : AggregateRoot<Guid>
{
    private const int MaxSeatCountPerReservation = 10;

    private readonly List<ReservationSeat> _reservationSeatList = [];


    protected Reservation()
    {
    }


    public Reservation(Guid scheduleId, CustomerId customerId, DateOnly screeningDate)
    {
        Id = Guid.CreateVersion7();
        ScheduledMovieShowId = scheduleId;
        CustomerId = customerId;


        AddDomainEvent(new ReservationCreatedEvent(Id, CustomerId, scheduleId));
        ScreeningDate = screeningDate;

        Status = ReservationStatus.Created;
    }

    public CustomerId CustomerId { get; } = null!;
    public Guid ScheduledMovieShowId { get; }
    public DateTime? ReservationTime { get; private set; }
    public DateTime? ExpirationTime { get; private set; }

    public DateOnly ScreeningDate { get; }
    public ReservationStatus Status { get; private set; }


    public IReadOnlyCollection<ReservationSeat> ReservationSeatList => _reservationSeatList.AsReadOnly();

    public void AddSeat(ReservationSeat reservationSeat)
    {
        if (_reservationSeatList.Count >= MaxSeatCountPerReservation)
            throw new BusinessException(ErrorCodes.MaxSeatsPerReservation).AddData(MaxSeatCountPerReservation);

        if (_reservationSeatList.Any(s => s.SeatPosition == reservationSeat.SeatPosition))
            throw new BusinessException(ErrorCodes.SeatAlreadyReserved)
                .AddData(reservationSeat.SeatPosition.Row)
                .AddData(reservationSeat.SeatPosition.Number);

        _reservationSeatList.Add(reservationSeat);
        AddDomainEvent(new SeatReservedEvent(Id, ScheduledMovieShowId, CustomerId, reservationSeat.SeatPosition));
    }

    public void RemoveSeat(SeatPosition seatPosition)
    {
        ReservationSeat? seat = _reservationSeatList.FirstOrDefault(s => s.SeatPosition == seatPosition);
        if (seat == null)
            throw new BusinessException(ErrorCodes.ReservedSeatNotFound)
                .AddData(seatPosition.Row)
                .AddData(seatPosition.Number);

        _reservationSeatList.Remove(seat);
        AddDomainEvent(new SeatReservationReleasedEvent(Id, seatPosition));
    }

    public void AddSeats(IEnumerable<ReservationSeat> seats)
    {
        foreach (ReservationSeat seat in seats) AddSeat(seat);
    }

    public bool HasSeat(SeatPosition seatPosition)
    {
        return _reservationSeatList.Any(s => s.SeatPosition == seatPosition);
    }

    public void Confirm(TimeOnly MovieStartTime)
    {
        if (_reservationSeatList.Count == 0)
            throw new BusinessException(ErrorCodes.NoSeatsReserved);


        DateTime movieStartDateTime = ScreeningDate.ToDateTime(MovieStartTime);
        ExpirationTime = movieStartDateTime.AddHours(-ReservationRules.ExpiresBeforeShowHours);

        ReservationTime = DomainClock.UtcNow;
        Status = ReservationStatus.Confirmed;
        AddDomainEvent(new ReservationConfirmedEvent(Id, CustomerId, ScheduledMovieShowId));
    }

    /// <summary>Called when the tickets issued for this reservation are paid. Idempotent.</summary>
    public void Complete()
    {
        if (Status == ReservationStatus.Completed) return;

        if (Status != ReservationStatus.Confirmed)
            throw new BusinessException(ErrorCodes.ReservationNotConfirmed);

        Status = ReservationStatus.Completed;
        AddDomainEvent(new ReservationCompletedEvent(Id, CustomerId, ScheduledMovieShowId));
    }

    public void Cancel()
    {
        if (Status == ReservationStatus.Canceled)
            return;

        if (Status == ReservationStatus.Expired)
            throw new BusinessException(ErrorCodes.CannotCancelExpiredReservation);

        Status = ReservationStatus.Canceled;
        AddDomainEvent(new ReservationCanceledEvent(Id, CustomerId, ScheduledMovieShowId));
    }

    public void Expire()
    {
        Status = ReservationStatus.Expired;
        AddDomainEvent(new ReservationExpiredEvent(Id, CustomerId, ScheduledMovieShowId));
    }

    public bool IsConfirmed()
    {
        return Status == ReservationStatus.Confirmed;
    }

    public bool IsExpired()
    {
        return Status == ReservationStatus.Expired || DomainClock.UtcNow > ExpirationTime;
    }
}