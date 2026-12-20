#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds.DomainEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.Exceptions;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;

/// <summary>
///     A short-lived claim of one customer on one seat of one screening. The seat is blocked for everybody else
///     from the moment the hold is created until it expires.
/// </summary>
public class SeatHold : AggregateRoot<Guid>
{
    public const int PendingHoldMinutes = 5;
    public const int ConfirmedHoldMinutes = 5;

    protected SeatHold()
    {
    } // For EF Core

    public SeatHold(Guid scheduledMovieShowId, CustomerId customerId, SeatPosition seatPosition, DateOnly screeningDate)
    {
        Id = Guid.CreateVersion7();
        ScheduledMovieShowId = scheduledMovieShowId;
        CustomerId = customerId;
        SeatPosition = seatPosition.Copy();
        Status = HoldStatus.Pending;
        ScreeningDate = screeningDate;
        ExpiresAt = DomainClock.UtcNow.AddMinutes(PendingHoldMinutes);

        AddDomainEvent(new SeatHoldStartedEvent(ScheduledMovieShowId, CustomerId, screeningDate, SeatPosition));
    }

    public Guid ScheduledMovieShowId { get; }
    public DateOnly ScreeningDate { get; }

    public CustomerId CustomerId { get; } = null!;
    public SeatPosition SeatPosition { get; } = null!;

    public DateTime? ExpiresAt { get; private set; }

    public HoldStatus Status { get; private set; }

    public void ConfirmHold()
    {
        if (IsExpired())
            throw new BusinessException(ErrorCodes.SeatHoldExpired);

        Status = HoldStatus.Confirmed;
        ExpiresAt = DomainClock.UtcNow.AddMinutes(ConfirmedHoldMinutes);
        AddDomainEvent(new SeatHoldConfirmedEvent(ScheduledMovieShowId, CustomerId, ScreeningDate, SeatPosition));
    }

    public void ExtendHold(TimeSpan additionalTime)
    {
        if (IsExpired())
            throw new BusinessException(ErrorCodes.SeatHoldExpired);

        ExpiresAt = ExpiresAt?.Add(additionalTime);
    }

    /// <summary>A hold without an expiry time is treated as expired, so it can never block a seat forever.</summary>
    public bool IsExpired()
    {
        return ExpiresAt is null || DomainClock.UtcNow > ExpiresAt;
    }

    public bool IsOwnedBy(CustomerId customerId)
    {
        return CustomerId == customerId;
    }

    public bool IsConfirmed()
    {
        return Status == HoldStatus.Confirmed && !IsExpired();
    }

    public bool CanBeConvertedToReservationOrPurchase()
    {
        return IsConfirmed();
    }
}
