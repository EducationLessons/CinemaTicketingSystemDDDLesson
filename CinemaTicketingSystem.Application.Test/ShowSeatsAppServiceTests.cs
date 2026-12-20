using CinemaTicketingSystem.Application.Contracts.Ticketing;
using CinemaTicketingSystem.Application.Test.core;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Holds;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

namespace CinemaTicketingSystem.Application.Test;

public class ShowSeatsAppServiceTests : BaseIntegrationTest
{
    private readonly IShowSeatsAppService _showSeatsAppService;

    public ShowSeatsAppServiceTests(IntegrationTestWebAppFactory factory) : base(factory)
    {
        _showSeatsAppService = GetService<IShowSeatsAppService>();
    }

    [Fact]
    public async Task GetSeats_ShowsTheHallAndMarksTheHeldSeatAsTaken()
    {
        Guid showId = Guid.NewGuid();
        Guid movieId = Guid.NewGuid();
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        DateOnly screeningDate = today.AddDays(10);
        DbContext.ScheduledMovieShows.Add(new ScheduledMovieShow(showId, movieId, Guid.NewGuid(), new TimeOnly(19, 0),
            new TimeOnly(21, 0), new Price(150m, "TRY"), SeatLayout.FromCodes(["A:1", "A:2", "B:1"]), today,
            today.AddDays(30)));
        DbContext.ShowMovies.Add(new ShowMovie(movieId, "Inception"));
        DbContext.SeatHolds.Add(new SeatHold(showId, CustomerId.New(), new SeatPosition("A", 1), screeningDate));
        await DbContext.SaveChangesAsync();

        var result = await _showSeatsAppService.GetSeats(showId, screeningDate);

        Assert.True(result.IsSuccess);
        GetShowSeatsResponse seats = result.Data!;
        Assert.Equal("Inception", seats.MovieTitle);
        Assert.Equal(new TimeOnly(19, 0), seats.StartTime);
        Assert.Equal(150m, seats.TicketPrice.Amount);
        Assert.Equal(
            [new ShowSeatDto("A", 1, false), new ShowSeatDto("A", 2, true), new ShowSeatDto("B", 1, true)],
            seats.Seats);
        Assert.Equal(2, seats.AvailableSeatCount);
    }

    [Fact]
    public async Task GetSeats_WithUnknownShow_ReturnsError()
    {
        var result = await _showSeatsAppService.GetSeats(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow));

        Assert.True(result.IsFail);
    }
}
