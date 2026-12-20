#region

using Ardalis.GuardClauses;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;

/// <summary>
///     Ticketing's own copy of a movie from Catalog: only the title, the one thing a ticket needs to show.
///     It arrives through Catalog's published MovieCreatedIntegrationEvent, the same event Scheduling consumes.
///     Its id is the id of the movie.
/// </summary>
public class ShowMovie : AggregateRoot<Guid>
{
    public const int TitleMaxLength = 200;

    protected ShowMovie()
    {
    }

    public ShowMovie(Guid movieId, string title)
    {
        Id = Guard.Against.Default(movieId);
        Title = Guard.Against.NullOrWhiteSpace(title).Trim();
        Guard.Against.InvalidInput(Title, nameof(title), value => value.Length <= TitleMaxLength,
            $"Title cannot exceed {TitleMaxLength} characters");
    }

    public string Title { get; private set; } = null!;
}
