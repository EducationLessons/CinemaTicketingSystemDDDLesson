using CinemaTicketingSystem.Application.Contracts.Catalog.Movie;
using CinemaTicketingSystem.Application.Test.core;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.IntegrationEvents;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Application.Test;

/// <summary>A subscriber that joined late gets the movies it missed: Catalog publishes them again.</summary>
public class MovieRepublishTests(IntegrationTestWebAppFactory factory) : BaseIntegrationTest(factory)
{
    [Fact]
    public async Task RepublishCreatedEvents_WritesOneMovieCreatedEventPerMovieToTheOutbox()
    {
        int movieCount = await DbContext.Movies.CountAsync();
        int before = await CountMovieCreatedEventsAsync();

        var result = await GetService<IMovieAppService>().RepublishCreatedEventsAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(movieCount, result.Data!.RepublishedMovieCount);
        Assert.Equal(before + movieCount, await CountMovieCreatedEventsAsync());
    }

    private Task<int> CountMovieCreatedEventsAsync()
    {
        return DbContext.OutboxMessages.CountAsync(message =>
            message.EventName.Contains(nameof(MovieCreatedIntegrationEvent)));
    }
}
