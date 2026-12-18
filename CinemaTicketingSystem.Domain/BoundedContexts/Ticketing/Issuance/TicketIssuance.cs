#region

using Ardalis.GuardClauses;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.DomainEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.Exceptions;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;

public enum TicketIssuanceStatus
{
    Created,
    Confirmed,
    Cancelled
}

public class TicketIssuance : AggregateRoot<Guid>
{
    private const int MaxTicketsPerPurchase = 10;

    /// <summary>How long an unpaid issuance keeps its seats.</summary>
    public const int PaymentWindowMinutes = 10;

    private readonly List<Ticket> _ticketList = [];

    protected TicketIssuance()
    {
    }

    public TicketIssuance(Guid scheduleId, CustomerId customerId, DateOnly screeningDate, Guid? reservationId = null)
    {
        ReservationId = reservationId;
        Id = Guid.CreateVersion7();
        ScheduledMovieShowId = scheduleId;
        CustomerId = customerId;
        ScreeningDate = screeningDate;
        Status = TicketIssuanceStatus.Created;
        PaymentDueUtc = DomainClock.UtcNow.AddMinutes(PaymentWindowMinutes);
    }

    /// <summary>
    ///     Issues tickets for the given seats and tells Purchases what is waiting to be paid. The amount is known only
    ///     once every ticket is added, so the event is raised here and not in the constructor.
    /// </summary>
    public static TicketIssuance Issue(Guid scheduleId, CustomerId customerId, DateOnly screeningDate,
        IEnumerable<SeatPosition> seats, Price ticketPrice, Guid? reservationId = null)
    {
        TicketIssuance issuance = new(scheduleId, customerId, screeningDate, reservationId);
        foreach (SeatPosition seat in seats) issuance.AddTicket(seat, ticketPrice);

        issuance.AddIntegrationEvent(new TicketIssuanceCreatedIntegrationEvent(issuance.Id, customerId,
            issuance.TotalPrice.Amount, issuance.TotalPrice.Currency, issuance.PaymentDueUtc!.Value));

        return issuance;
    }


    public CustomerId CustomerId { get; } = null!;
    public Guid ScheduledMovieShowId { get; }

    /// <summary>Set when the tickets were issued for the seats of a reservation.</summary>
    public Guid? ReservationId { get; private set; }
    public DateOnly ScreeningDate { get; private set; }


    public bool IsDiscountApplied { get; private set; }

    public TicketIssuanceStatus Status { get; private set; }

    /// <summary>Until this moment the unpaid issuance keeps its seats; afterwards they are free again.</summary>
    public DateTime? PaymentDueUtc { get; private set; }

    public Price TotalPrice { get; private set; } = null!;


    public IReadOnlyCollection<Ticket> TicketList => _ticketList.AsReadOnly();

    public bool IsConfirmed()
    {
        return Status == TicketIssuanceStatus.Confirmed;
    }

    public bool IsPaymentOverdue()
    {
        return Status == TicketIssuanceStatus.Created && (PaymentDueUtc is null || DomainClock.UtcNow > PaymentDueUtc);
    }

    /// <summary>Created, and still inside its payment window.</summary>
    public bool IsAwaitingPayment()
    {
        return Status == TicketIssuanceStatus.Created && !IsPaymentOverdue();
    }

    /// <summary>
    ///     A seat is taken by this issuance from the moment it is created: first while it waits for payment,
    ///     then for good once it is paid. A cancelled or overdue issuance takes no seat.
    /// </summary>
    public bool OccupiesSeat(SeatPosition seatPosition)
    {
        return (IsConfirmed() || IsAwaitingPayment()) && HasTicketForSeat(seatPosition);
    }

    /// <summary>Idempotent: confirming an already confirmed issuance changes nothing and raises no event.</summary>
    public void Confirm()
    {
        if (IsConfirmed()) return;

        // The seats of a cancelled issuance may belong to somebody else by now.
        if (Status == TicketIssuanceStatus.Cancelled)
            throw new BusinessException(ErrorCodes.TicketIssuanceCancelled);

        Status = TicketIssuanceStatus.Confirmed;
        AddDomainEvent(new TicketIssuanceConfirmedEvent(Id, CustomerId, ScheduledMovieShowId, ScreeningDate,
            TicketList.Select(t => t.SeatPosition).ToList(), ReservationId));
    }

    /// <summary>
    ///     Purchases reports that these tickets were paid. A payment that arrives after the issuance was cancelled
    ///     cannot confirm it (its seats may be somebody else's by now), so Purchases is told to give the money back.
    /// </summary>
    public void ConfirmPayment(Guid purchaseId)
    {
        if (Status == TicketIssuanceStatus.Cancelled)
        {
            AddIntegrationEvent(new PurchaseRejectedIntegrationEvent(purchaseId, Id,
                ErrorCodes.TicketIssuanceCancelled));
            return;
        }

        Confirm();
    }

    /// <summary>Frees the seats of an unpaid issuance. Idempotent; a paid issuance cannot be cancelled.</summary>
    public void Cancel()
    {
        if (Status == TicketIssuanceStatus.Cancelled) return;

        if (IsConfirmed())
            throw new BusinessException(ErrorCodes.TicketIssuanceAlreadyPaid);

        Status = TicketIssuanceStatus.Cancelled;
        // Purchases stops accepting a payment for it.
        AddIntegrationEvent(new TicketIssuanceCancelledIntegrationEvent(Id));
    }

    public void AddTicket(SeatPosition seatPosition, Price price)
    {
        if (_ticketList.Count >= MaxTicketsPerPurchase)

            throw new BusinessException(ErrorCodes.MaxTicketsExceeded).AddData(MaxTicketsPerPurchase);

        if (_ticketList.Any(t => t.SeatPosition == seatPosition))
            throw new BusinessException(ErrorCodes.DuplicateSeat).AddData(seatPosition.Row)
                .AddData(seatPosition.Number);
        _ticketList.Add(new Ticket(seatPosition, price));
        ApplyBulkDiscountIfEligible();
        CalculateTotalPrice();
    }

    public void RemoveTicket(SeatPosition seatPosition)
    {
        Ticket? ticket = _ticketList.FirstOrDefault(t => t.SeatPosition == seatPosition);
        if (ticket is null)
            throw new BusinessException(ErrorCodes.TicketNotFound).AddData(seatPosition.Row)
                .AddData(seatPosition.Number);

        _ticketList.Remove(ticket);
        AddDomainEvent(new TicketReleasedEvent(ticket.Id));

        ApplyBulkDiscountIfEligible();
    }

    private void ApplyBulkDiscountIfEligible()
    {
        IsDiscountApplied = _ticketList.Count >= 3;
    }

    private void CalculateTotalPrice()
    {
        // Always a new Price: with a single ticket, summing would hand back the ticket's own Price instance,
        // and one value object must never be shared by two owners.
        string currency = _ticketList[0].Price.Currency;
        Price baseTotal = _ticketList
            .Select(t => t.Price)
            .Aggregate(new Price(0, currency), (total, next) => total + next);

        if (!IsDiscountApplied)
        {
            TotalPrice = baseTotal;
        }
        else
        {
            decimal discountMultiplier = 0.9m; // 10% off
            TotalPrice = new Price(baseTotal.Amount * discountMultiplier, baseTotal.Currency);
        }
    }

    public void MarkTicketsAsUsed()
    {
        foreach (Ticket ticket in _ticketList)
        {
            ticket.MarkAsUsed();
            AddDomainEvent(new TicketUsedEvent(ticket.Id, CustomerId!.Value, DomainClock.UtcNow));
        }
    }

    public bool HasTicketForSeat(SeatPosition seatPosition)
    {
        return _ticketList.Any(t => t.SeatPosition == seatPosition);
    }
}