using System.Net;
using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.Purchase;
using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Application.Test.core;
using CinemaTicketingSystem.Domain.BoundedContexts.Purchases;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Infrastructure.Persistence;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;
using CinemaTicketingSystem.WebApi.Host.Payments;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CinemaTicketingSystem.Application.Test;

/// <summary>The services the web app calls for a customer: the programme, payment and "my tickets".</summary>
[Collection(IntegrationTestCollection.Name)]
public class CustomerFlowServicesTests(IntegrationTestWebAppFactory factory)
{
    private readonly Guid _customerId = Guid.NewGuid();
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>A scope of the API whose signed-in user is this test's customer.</summary>
    private IServiceScope ScopeAsCustomer()
    {
        return factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUserContext>();
            services.AddScoped<IUserContext>(_ => new FakeUserContext(_customerId));
        })).Services.CreateScope();
    }

    private static async Task<ScheduledMovieShow> AddShowAsync(AppDbContext db, string title, DateOnly first,
        DateOnly last)
    {
        Guid movieId = Guid.NewGuid();
        ScheduledMovieShow show = new(Guid.NewGuid(), movieId, Guid.NewGuid(), new TimeOnly(20, 0),
            new TimeOnly(22, 0), new Price(150m, "TRY"), SeatLayout.FromCodes(["A:1", "A:2", "A:3"]), first, last);
        db.ScheduledMovieShows.Add(show);
        db.ShowMovies.Add(new ShowMovie(movieId, title));
        await db.SaveChangesAsync();
        return show;
    }

    private async Task<Guid> AddPaymentRequestAsync(AppDbContext db, decimal amount)
    {
        PaymentRequest request = new(Guid.NewGuid(), PayerId.From(_customerId), new Price(amount, "TRY"),
            DateTime.UtcNow.AddMinutes(10));
        db.PaymentRequests.Add(request);
        await db.SaveChangesAsync();
        return request.Id;
    }

    private static CreatePurchaseRequest Pay(Guid issuanceId, string cardNumber, decimal amount)
    {
        return new CreatePurchaseRequest(cardNumber, "Test Customer", "12/30", "123", new PriceDto(amount, "TRY"),
            issuanceId);
    }

    [Fact]
    public async Task Purchase_WithInsufficientFunds_IsRefusedAndRecordsNothing_ThenAnotherCardPays()
    {
        using IServiceScope scope = ScopeAsCustomer();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Guid issuanceId = await AddPaymentRequestAsync(db, 300m);
        IPurchaseAppService purchases = scope.ServiceProvider.GetRequiredService<IPurchaseAppService>();

        var refused = await purchases.Create(Pay(issuanceId, FakePaymentGateway.InsufficientFundsCardNumber, 300m));

        Assert.Equal(HttpStatusCode.PaymentRequired, refused.Status);
        Assert.Matches("(?i)insufficient|bakiye", refused.ProblemDetails!.Title);
        Assert.False(await db.Purchases.AnyAsync(purchase => purchase.TicketIssuanceId == issuanceId));

        var paid = await purchases.Create(Pay(issuanceId, "4111111111111111", 300m));

        Assert.True(paid.IsSuccess);
        Assert.True(await db.Purchases.AnyAsync(purchase => purchase.TicketIssuanceId == issuanceId));
    }

    [Fact]
    public async Task Purchase_InsufficientFundsAndDeclinedCard_GiveDifferentMessages()
    {
        using IServiceScope scope = ScopeAsCustomer();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Guid issuanceId = await AddPaymentRequestAsync(db, 150m);
        IPurchaseAppService purchases = scope.ServiceProvider.GetRequiredService<IPurchaseAppService>();

        var insufficient = await purchases.Create(Pay(issuanceId, FakePaymentGateway.InsufficientFundsCardNumber, 150m));
        var declined = await purchases.Create(Pay(issuanceId, FakePaymentGateway.DeclinedCardNumber, 150m));

        Assert.Equal(HttpStatusCode.PaymentRequired, insufficient.Status);
        Assert.Equal(HttpStatusCode.PaymentRequired, declined.Status);
        Assert.NotEqual(insufficient.ProblemDetails!.Title, declined.ProblemDetails!.Title);
    }

    [Fact]
    public async Task BookableShows_ListTheShowWithItsTitle_AndLeaveOutAShowThatHasEnded()
    {
        using IServiceScope scope = ScopeAsCustomer();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        string title = "Bookable " + Guid.NewGuid().ToString("N")[..6];
        ScheduledMovieShow running = await AddShowAsync(db, title, Today.AddDays(2), Today.AddDays(20));
        ScheduledMovieShow ended = await AddShowAsync(db, title + " old", Today.AddDays(-20), Today.AddDays(-1));

        var result = await scope.ServiceProvider.GetRequiredService<IShowsAppService>().GetBookableShows();

        ShowSummaryDto show = Assert.Single(result.Data!, item => item.ScheduledMovieShowId == running.Id);
        Assert.Equal(title, show.MovieTitle);
        Assert.Equal(Today.AddDays(2), show.FirstBookableDate);
        Assert.Equal(3, show.HallSeatCount);
        Assert.DoesNotContain(result.Data!, item => item.ScheduledMovieShowId == ended.Id);
    }

    [Fact]
    public async Task MyTickets_ShowOnlyThisCustomersIssuancesAndReservations_WithTheirState()
    {
        using IServiceScope scope = ScopeAsCustomer();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ScheduledMovieShow show = await AddShowAsync(db, "Mine", Today.AddDays(1), Today.AddDays(30));
        DateOnly date = Today.AddDays(5);

        TicketIssuance paid = TicketIssuance.Issue(show.Id, _customerId, date, [new SeatPosition("A", 1)],
            new Price(150m, "TRY"));
        paid.Confirm();
        TicketIssuance waiting = TicketIssuance.Issue(show.Id, _customerId, date, [new SeatPosition("A", 2)],
            new Price(150m, "TRY"));
        TicketIssuance someoneElses = TicketIssuance.Issue(show.Id, Guid.NewGuid(), date,
            [new SeatPosition("A", 3)], new Price(150m, "TRY"));
        Reservation reservation = new(show.Id, _customerId, date);
        reservation.AddSeat(new ReservationSeat(new SeatPosition("B", 1)));
        reservation.AddSeat(new ReservationSeat(new SeatPosition("A", 3)));
        reservation.Confirm(show.StartTime);
        db.AddRange(paid, waiting, someoneElses, reservation);
        await db.SaveChangesAsync();
        IMyTicketsAppService myTickets = scope.ServiceProvider.GetRequiredService<IMyTicketsAppService>();

        List<MyIssuanceDto> issuances = (await myTickets.GetIssuances()).Data!;
        List<MyReservationDto> reservations = (await myTickets.GetReservations()).Data!;

        Assert.Equal(2, issuances.Count);
        Assert.Equal(MyIssuanceStatus.Paid, issuances.Single(item => item.TicketIssuanceId == paid.Id).Status);
        MyIssuanceDto open = issuances.Single(item => item.TicketIssuanceId == waiting.Id);
        Assert.Equal(MyIssuanceStatus.AwaitingPayment, open.Status);
        Assert.Equal("Mine", open.MovieTitle);
        Assert.Equal(150m, open.TotalPrice.Amount);
        MyReservationDto mine = Assert.Single(reservations);
        Assert.Equal("Confirmed", mine.Status);
        Assert.Equal([new SeatPositionDto("A", 3), new SeatPositionDto("B", 1)], mine.Seats);
        Assert.Equal(150m, mine.TicketPrice!.Amount);
    }

    private async Task<(ISeatHoldAppService Holds, Guid ShowId, DateOnly Date)> HoldTwoSeatsAsync(IServiceScope scope)
    {
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ScheduledMovieShow show = await AddShowAsync(db, "Hold", Today.AddDays(1), Today.AddDays(30));
        DateOnly date = Today.AddDays(3);
        ISeatHoldAppService holds = scope.ServiceProvider.GetRequiredService<ISeatHoldAppService>();
        AppResult held = await holds.CreateAsync(new CreateSeatHoldRequest(
            [new SeatPositionDto("A", 2), new SeatPositionDto("A", 1)], show.Id, date));
        Assert.True(held.IsSuccess);
        return (holds, show.Id, date);
    }

    [Fact]
    public async Task GetMine_ReturnsLiveHoldsWithSecondsLeft()
    {
        using IServiceScope scope = ScopeAsCustomer();
        (ISeatHoldAppService holds, Guid showId, DateOnly date) = await HoldTwoSeatsAsync(scope);

        List<MySeatHoldDto> pending = (await holds.GetMineAsync(showId, date)).Data!;

        Assert.Equal([("A", 1, "Pending"), ("A", 2, "Pending")],
            pending.Select(hold => (hold.Row, hold.Number, hold.Status)));
        Assert.All(pending, hold => Assert.InRange(hold.SecondsLeft, 1, 300));

        Assert.True((await holds.ConfirmAsync(new ConfirmSeatHoldRequest(showId, date))).IsSuccess);
        List<MySeatHoldDto> confirmed = (await holds.GetMineAsync(showId, date)).Data!;

        Assert.All(confirmed, hold => Assert.Equal("Confirmed", hold.Status));
        Assert.All(confirmed, hold => Assert.InRange(hold.SecondsLeft, 1, 300));
    }

    [Fact]
    public async Task GetMine_SkipsExpiredHolds()
    {
        using IServiceScope scope = ScopeAsCustomer();
        (ISeatHoldAppService holds, Guid showId, DateOnly date) = await HoldTwoSeatsAsync(scope);

        try
        {
            DomainClock.Use(new ShiftedTime(TimeSpan.FromMinutes(6)));

            Assert.Empty((await holds.GetMineAsync(showId, date)).Data!);
        }
        finally
        {
            DomainClock.Reset();
        }
    }

    private sealed class ShiftedTime(TimeSpan shift) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + shift;
    }
}
