#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.Domain.Test.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.Test.BoundedContexts.Ticketing.Services;

[Collection(DomainClockCollection.Name)]
public class SeatAvailabilityServiceTests : IDisposable
{
    private static readonly Guid ShowId = Guid.NewGuid();
    private static readonly DateOnly Date = new(2027, 2, 1);
    private static readonly SeatPosition A1 = new("A", 1);
    private static readonly SeatPosition A2 = new("A", 2);
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly CustomerId _me = CustomerId.New();
    private readonly CustomerId _other = CustomerId.New();
    private readonly SeatAvailabilityService _service = new();

    public SeatAvailabilityServiceTests()
    {
        DomainClock.Use(_clock);
    }

    public void Dispose()
    {
        DomainClock.Reset();
    }

    private static TicketIssuance Sold(CustomerId customer, params SeatPosition[] seats)
    {
        TicketIssuance issuance = new(ShowId, customer, Date);
        foreach (SeatPosition seat in seats) issuance.AddTicket(seat, new Price(100, "TRY"));
        issuance.Confirm();
        return issuance;
    }

    private static Reservation Reserved(CustomerId customer, params SeatPosition[] seats)
    {
        Reservation reservation = new(ShowId, customer, Date);
        foreach (SeatPosition seat in seats) reservation.AddSeat(new ReservationSeat(seat));
        reservation.Confirm(new TimeOnly(19, 0));
        return reservation;
    }

    private DomainResult Check(SeatHold[]? holds = null, TicketIssuance[]? sold = null, Reservation[]? reserved = null)
    {
        return _service.EnsureSeatsAreFree(_me, [A1], holds ?? [], sold ?? [], reserved ?? []);
    }

    [Fact]
    public void FreeSeat_IsAllowed()
    {
        Assert.True(Check().IsSuccess);
    }

    [Fact]
    public void SeatHeldByAnotherCustomer_IsRefused_EvenBeforeTheHoldIsConfirmed()
    {
        DomainResult result = Check(holds: [new SeatHold(ShowId, _other, A1, Date)]);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.SeatAlreadyHeld, result.Error);
    }

    [Fact]
    public void ExpiredHoldOfAnotherCustomer_DoesNotBlockTheSeat()
    {
        SeatHold hold = new(ShowId, _other, A1, Date);
        _clock.Advance(TimeSpan.FromMinutes(SeatHold.PendingHoldMinutes + 1));

        Assert.True(Check(holds: [hold]).IsSuccess);
    }

    [Fact]
    public void OwnHold_DoesNotBlockTheSeat()
    {
        Assert.True(Check(holds: [new SeatHold(ShowId, _me, A1, Date)]).IsSuccess);
    }

    [Fact]
    public void SoldSeat_IsRefused()
    {
        DomainResult result = Check(sold: [Sold(_other, A1)]);

        Assert.Equal(ErrorCodes.DuplicateSeat, result.Error);
    }

    [Fact]
    public void SeatReservedByAnotherCustomer_IsRefused_ButOwnReservationIsNot()
    {
        Assert.Equal(ErrorCodes.SeatAlreadyReserved, Check(reserved: [Reserved(_other, A1)]).Error);
        Assert.True(Check(reserved: [Reserved(_me, A1)]).IsSuccess);
    }

    [Fact]
    public void CountAvailableSeats_SubtractsSeats_NotReservations()
    {
        // One reservation with two seats and one sold seat: 3 of 10 seats are taken, not 2.
        int available = _service.CountAvailableSeats(10, [Sold(_other, new SeatPosition("B", 1))],
            [Reserved(_other, A1, A2)]);

        Assert.Equal(7, available);
    }

    [Fact]
    public void FindTakenSeats_ListsHeldSoldAndReservedSeats_AndLeavesTheRestFree()
    {
        SeatPosition a3 = new("A", 3);
        SeatPosition a4 = new("A", 4);

        IReadOnlySet<SeatPosition> taken = _service.FindTakenSeats(
            [new SeatHold(ShowId, _other, A1, Date)], [Sold(_other, A2)], [Reserved(_other, a3)]);

        Assert.Equal(3, taken.Count);
        Assert.Contains(A1, taken);
        Assert.Contains(A2, taken);
        Assert.Contains(a3, taken);
        Assert.DoesNotContain(a4, taken);
    }

    [Fact]
    public void FindTakenSeats_IgnoresAnExpiredHold()
    {
        SeatHold hold = new(ShowId, _other, A1, Date);
        _clock.Advance(TimeSpan.FromMinutes(SeatHold.PendingHoldMinutes + 1));

        Assert.Empty(_service.FindTakenSeats([hold], [], []));
    }
}
