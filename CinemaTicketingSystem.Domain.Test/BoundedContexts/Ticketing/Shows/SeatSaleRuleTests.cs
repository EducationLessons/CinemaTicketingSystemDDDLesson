#region

using CinemaTicketingSystem.Domain.BoundedContexts.Purchases;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Services;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.Domain.Test.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.Exceptions;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.Test.BoundedContexts.Ticketing.Shows;

[Collection(DomainClockCollection.Name)]
public class SeatSaleRuleTests : IDisposable
{
    private static readonly Guid ShowId = Guid.NewGuid();
    private static readonly DateOnly Date = new(2027, 2, 1);
    private static readonly SeatPosition A1 = new("A", 1);
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly CustomerId _me = CustomerId.New();
    private readonly CustomerId _other = CustomerId.New();
    private readonly SeatAvailabilityService _service = new();

    public SeatSaleRuleTests()
    {
        DomainClock.Use(_clock);
    }

    public void Dispose()
    {
        DomainClock.Reset();
    }

    private static TicketIssuance Order(CustomerId customer)
    {
        TicketIssuance issuance = new(ShowId, customer, Date);
        issuance.AddTicket(A1, new Price(100, "TRY"));
        return issuance;
    }

    private DomainResult CanTakeA1(CustomerId customer, params TicketIssuance[] issuances)
    {
        return _service.EnsureSeatsAreFree(customer, [A1], [], issuances, []);
    }

    [Fact]
    public void UnpaidOrder_KeepsItsSeat_ForEverybodyIncludingItsOwnCustomer()
    {
        TicketIssuance order = Order(_other);

        Assert.True(order.OccupiesSeat(A1));
        Assert.Equal(ErrorCodes.SeatAwaitingPayment, CanTakeA1(_me, order).Error);
        Assert.Equal(ErrorCodes.SeatAwaitingPayment, CanTakeA1(_other, order).Error);
    }

    [Fact]
    public void UnpaidOrder_FreesItsSeat_WhenThePaymentTimeRunsOut()
    {
        TicketIssuance order = Order(_other);

        _clock.Advance(TimeSpan.FromMinutes(TicketIssuance.PaymentWindowMinutes + 1));

        Assert.True(order.IsPaymentOverdue());
        Assert.False(order.OccupiesSeat(A1));
        Assert.True(CanTakeA1(_me, order).IsSuccess);
    }

    [Fact]
    public void PaidOrder_KeepsItsSeatForGood()
    {
        TicketIssuance order = Order(_other);
        order.Confirm();

        _clock.Advance(TimeSpan.FromDays(1));

        Assert.Equal(ErrorCodes.DuplicateSeat, CanTakeA1(_me, order).Error);
    }

    [Fact]
    public void CancelledOrder_CannotBeConfirmed_AndPaidOrderCannotBeCancelled()
    {
        TicketIssuance cancelled = Order(_me);
        cancelled.Cancel();
        Assert.Throws<BusinessException>(() => cancelled.Confirm());

        TicketIssuance paid = Order(_me);
        paid.Confirm();
        Assert.Throws<BusinessException>(() => paid.Cancel());
    }

    [Fact]
    public void Screening_CanBeBookedOnlyOnItsDays_AndBeforeItStarts()
    {
        ScheduledMovieShow show = new(ShowId, Guid.NewGuid(), Guid.NewGuid(), new TimeOnly(19, 0),
            new TimeOnly(20, 30), new Price(100, "TRY"), SeatLayout.From([A1]), new DateOnly(2027, 1, 5),
            new DateOnly(2027, 1, 31));

        Assert.True(show.EnsureCanBeBooked(new DateOnly(2027, 1, 10)).IsSuccess); // today, 19:00 is still ahead
        Assert.Equal(ErrorCodes.ScreeningDatePassed, show.EnsureCanBeBooked(new DateOnly(2027, 1, 9)).Error);
        Assert.Equal(ErrorCodes.ScreeningDateOutOfRange, show.EnsureCanBeBooked(new DateOnly(2027, 2, 1)).Error);
        Assert.Equal(ErrorCodes.ScreeningDateOutOfRange, show.EnsureCanBeBooked(new DateOnly(2027, 1, 4)).Error);
    }

    [Fact]
    public void PaymentRequest_IsPayableOnce_InTime_ForTheExactAmount()
    {
        PaymentRequest request = new(Guid.NewGuid(), PayerId.New(), new Price(200, "TRY"),
            DomainClock.UtcNow.AddMinutes(10));

        Assert.Equal(ErrorCodes.PurchasePriceMismatch, request.EnsurePayable(new Price(1, "TRY")).Error);
        Assert.True(request.EnsurePayable(new Price(200, "TRY")).IsSuccess);

        request.MarkPaid();
        Assert.Equal(ErrorCodes.TicketIssuanceAlreadyPaid, request.EnsurePayable(new Price(200, "TRY")).Error);
    }

    [Fact]
    public void PaymentRequest_IsRefused_AfterTheDeadline_OrWhenCancelled()
    {
        PaymentRequest late = new(Guid.NewGuid(), PayerId.New(), new Price(200, "TRY"),
            DomainClock.UtcNow.AddMinutes(10));
        _clock.Advance(TimeSpan.FromMinutes(11));
        Assert.Equal(ErrorCodes.PaymentWindowExpired, late.EnsurePayable(new Price(200, "TRY")).Error);

        PaymentRequest cancelled = new(Guid.NewGuid(), PayerId.New(), new Price(200, "TRY"),
            DomainClock.UtcNow.AddMinutes(10));
        cancelled.Cancel();
        Assert.Equal(ErrorCodes.TicketIssuanceCancelled, cancelled.EnsurePayable(new Price(200, "TRY")).Error);
    }

    [Fact]
    public void Aggregates_StoreACopyOfTheValueObjectsTheyAreHanded()
    {
        Price price = new(100, "TRY");
        PaymentRequest request = new(Guid.NewGuid(), PayerId.New(), price, DomainClock.UtcNow.AddMinutes(10));
        Purchase purchase = new(PayerId.New(), request.AmountDue, request.Id, "pay_test");

        Assert.NotSame(price, request.AmountDue);
        Assert.NotSame(request.AmountDue, purchase.TotalPrice);
        Assert.Equal(request.AmountDue, purchase.TotalPrice);
    }
}
