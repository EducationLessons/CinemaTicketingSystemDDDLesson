#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;

#endregion

namespace CinemaTicketingSystem.Domain.Test.BoundedContexts.Ticketing.Shows;

public class ShowMovieTests
{
    [Fact]
    public void Constructor_KeepsTheMovieIdAndTheTrimmedTitle()
    {
        Guid movieId = Guid.NewGuid();

        ShowMovie movie = new(movieId, "  Inception ");

        Assert.Equal(movieId, movie.Id);
        Assert.Equal("Inception", movie.Title);
    }

    [Fact]
    public void Constructor_RejectsAnEmptyMovieId()
    {
        Assert.Throws<ArgumentException>(() => new ShowMovie(Guid.Empty, "Inception"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsABlankTitle(string title)
    {
        Assert.Throws<ArgumentException>(() => new ShowMovie(Guid.NewGuid(), title));
    }

    [Fact]
    public void Constructor_RejectsATitleLongerThanTheLimit()
    {
        string title = new('a', ShowMovie.TitleMaxLength + 1);

        Assert.Throws<ArgumentException>(() => new ShowMovie(Guid.NewGuid(), title));
    }
}
