#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.Exceptions;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.Test.BoundedContexts.Ticketing.Holds;

[Collection(DomainClockCollection.Name)]
public class SeatHoldTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly FixedTimeProvider _clock = new(Now);

    public SeatHoldTests()
    {
        DomainClock.Use(_clock);
    }

    public void Dispose()
    {
        DomainClock.Reset();
    }

    private static SeatHold NewHold()
    {
        return new SeatHold(Guid.NewGuid(), CustomerId.New(), new SeatPosition("A", 1), new DateOnly(2027, 2, 1));
    }

    [Fact]
    public void NewHold_IsPending_AndExpiresAfterThePendingWindow()
    {
        SeatHold hold = NewHold();

        Assert.Equal(HoldStatus.Pending, hold.Status);
        Assert.Equal(Now.UtcDateTime.AddMinutes(SeatHold.PendingHoldMinutes), hold.ExpiresAt);
        Assert.False(hold.IsExpired());
        Assert.False(hold.CanBeConvertedToReservationOrPurchase());
    }

    [Fact]
    public void PendingHold_ThatIsNeverConfirmed_Expires()
    {
        SeatHold hold = NewHold();

        _clock.Advance(TimeSpan.FromMinutes(SeatHold.PendingHoldMinutes + 1));

        Assert.True(hold.IsExpired());
    }

    [Fact]
    public void ConfirmHold_MakesTheHoldConvertible_AndRestartsTheTimer()
    {
        SeatHold hold = NewHold();
        _clock.Advance(TimeSpan.FromMinutes(2));

        hold.ConfirmHold();

        Assert.Equal(HoldStatus.Confirmed, hold.Status);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime.AddMinutes(SeatHold.ConfirmedHoldMinutes), hold.ExpiresAt);
        Assert.True(hold.CanBeConvertedToReservationOrPurchase());
    }

    [Fact]
    public void ConfirmHold_AfterExpiry_Throws()
    {
        SeatHold hold = NewHold();
        _clock.Advance(TimeSpan.FromMinutes(SeatHold.PendingHoldMinutes + 1));

        Assert.Throws<BusinessException>(() => hold.ConfirmHold());
    }
}

/// <summary>Tests that replace the static <see cref="DomainClock" /> must not run in parallel with each other.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class DomainClockCollection
{
    public const string Name = "DomainClock";
}

public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    private DateTimeOffset _now = now;

    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }

    public void Advance(TimeSpan by)
    {
        _now = _now.Add(by);
    }
}
