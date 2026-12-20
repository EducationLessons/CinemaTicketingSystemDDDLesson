using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.IntegrationEvents;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

namespace CinemaTicketingSystem.Domain.BoundedContexts.Catalog.UnitTests;

public class MovieTests
{
    [Fact]
    public void Constructor_PublishesTheMovieWithItsTitleForEverySubscriber()
    {
        Movie movie = new(" Inception ", new Duration(148), "https://example.com/inception.jpg",
            ScreeningTechnology.IMAX);

        MovieCreatedIntegrationEvent published =
            Assert.IsType<MovieCreatedIntegrationEvent>(Assert.Single(movie.IntegrationEvents));

        Assert.Equal(movie.Id, published.MovieId);
        Assert.Equal("Inception", published.Title);
        Assert.Equal(148, published.DurationMinutes);
        Assert.Equal((int)ScreeningTechnology.IMAX, published.SupportedTechnology);
        Assert.Null(published.EarliestScreeningDate);
    }

    [Fact]
    public void RepublishCreated_PublishesTheSameContractAgain()
    {
        Movie movie = new("Inception", new Duration(148), "https://example.com/p.png", ScreeningTechnology.IMAX);
        MovieCreatedIntegrationEvent first = Assert.IsType<MovieCreatedIntegrationEvent>(Assert.Single(movie.IntegrationEvents));
        movie.ClearIntegrationEvents();

        movie.RepublishCreated();

        Assert.Equal(first, Assert.IsType<MovieCreatedIntegrationEvent>(Assert.Single(movie.IntegrationEvents)));
    }
}
