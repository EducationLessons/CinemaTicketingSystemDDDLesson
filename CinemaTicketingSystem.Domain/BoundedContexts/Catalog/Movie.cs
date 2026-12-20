#region

using Ardalis.GuardClauses;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.DomainEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.IntegrationEvents;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Catalog;

public class Movie : AggregateRoot<Guid>
{
    public Movie(string title, Duration duration, string posterImageUrl) : this(title, duration, posterImageUrl,
        ScreeningTechnology.Standard)
    {
    }

    public Movie(string title, Duration duration, string posterImageUrl, ScreeningTechnology supportedTechnology,
        DateTime? earliestShowingDate = null)
    {
        Id = Guid.CreateVersion7();
        SetTitle(title);
        SetPosterImageUrl(posterImageUrl);

        Duration = Guard.Against.Null(duration);

        SupportedTechnology = supportedTechnology;

        if (earliestShowingDate.HasValue) SetEarliestShowingDate(earliestShowingDate.Value);

        // Published for every subscriber: Scheduling and Ticketing each keep their own copy of the movie.
        PublishCreated();
    }

    /// <summary>
    ///     Publishes the movie's public contract once more. A subscriber that joined after the movie was created
    ///     never received it; every subscriber ignores a movie it already has, so the others are not affected.
    /// </summary>
    public void RepublishCreated()
    {
        PublishCreated();
    }

    private void PublishCreated()
    {
        AddIntegrationEvent(new MovieCreatedIntegrationEvent(Id, Title, Duration.Minutes, (int)SupportedTechnology,
            EarliestShowingDate is { } date ? DateOnly.FromDateTime(date) : null));
    }

    public Movie()
    {
    }

    public string Title { get; private set; } = null!;
    public string? OriginalTitle { get; private set; }

    public ScreeningTechnology SupportedTechnology { get; private set; } = ScreeningTechnology.Standard;
    public string PosterImageUrl { get; private set; } = null!;
    public string? Description { get; private set; }
    public Duration Duration { get; private set; } = null!;
    public DateTime? EarliestShowingDate { get; private set; }
    public DateTime? ShowingStartDate { get; private set; }
    public DateTime? ShowingEndDate { get; private set; }
    public bool IsCurrentlyShowing { get; private set; }

    // Earliest Showing Date Management
    public void SetEarliestShowingDate(DateTime earliestDate)
    {
        Guard.Against.InvalidInput(earliestDate,
            nameof(ShowingStartDate), _ => CheckEarliestShowingDate(earliestDate),
            $"Current showing start date ({ShowingStartDate:yyyy-MM-dd}) cannot be earlier than earliest showing date ({EarliestShowingDate:yyyy-MM-dd})");

        EarliestShowingDate = earliestDate.Date;
    }

    private bool CheckEarliestShowingDate(DateTime earliestDate)
    {
        if (!ShowingStartDate.HasValue) return true;

        return earliestDate.Date >= ShowingStartDate.Value;
    }


    public void ClearEarliestShowingDate()
    {
        EarliestShowingDate = null;
    }

    public bool CanStartShowingOn(DateTime date)
    {
        if (!EarliestShowingDate.HasValue)
            return true;

        return date.Date >= EarliestShowingDate.Value;
    }

    public int GetDaysUntilEarliestShowing()
    {
        if (!EarliestShowingDate.HasValue)
            return 0;

        int days = (EarliestShowingDate.Value - DomainClock.UtcNow.Date).Days;
        return Math.Max(0, days);
    }

    public bool IsAvailableForImmediateShowing()
    {
        return !EarliestShowingDate.HasValue || DomainClock.UtcNow.Date >= EarliestShowingDate.Value;
    }

    public void SetCurrentlyShowing(bool isShowing)
    {
        IsCurrentlyShowing = isShowing;
        if (isShowing)
        {
            if (!ShowingStartDate.HasValue)
                StartShowing();
        }
        else
        {
            if (ShowingStartDate.HasValue) EndShowing();
        }
    }

    // Title Management Helper Methods
    public void SetTitle(string title)
    {
        title = Guard.Against.NullOrWhiteSpace(title);
        Guard.Against.InvalidInput(title, nameof(title), _ => title.Length < MovieConst.TitleMaxLength,
            $"Title cannot exceed {MovieConst.TitleMaxLength} characters");
        Title = title.Trim();
    }

    public void SetPosterImageUrl(string posterImageUrl)
    {
        posterImageUrl = Guard.Against.NullOrWhiteSpace(posterImageUrl);


        Guard.Against.InvalidInput(posterImageUrl, nameof(posterImageUrl),
            _ => posterImageUrl.Length < MovieConst.PosterImageUrlMaxLength,
            $"Poster Image URL cannot exceed {MovieConst.PosterImageUrlMaxLength} characters");


        Guard.Against.InvalidInput(posterImageUrl, nameof(posterImageUrl),
            x => Uri.TryCreate(posterImageUrl, UriKind.Absolute, out _),
            "Invalid poster image URL");

        PosterImageUrl = posterImageUrl.Trim();
    }

    public void SetOriginalTitle(string originalTitle)
    {
        originalTitle = Guard.Against.NullOrWhiteSpace(originalTitle);
        Guard.Against.InvalidInput(originalTitle, nameof(originalTitle),
            _ => originalTitle.Length < MovieConst.OriginalTitleMaxLength,
            $"Original Title cannot exceed {MovieConst.OriginalTitleMaxLength} characters");

        OriginalTitle = originalTitle.Trim();
    }

    public bool HasOriginalTitle()
    {
        return !string.IsNullOrWhiteSpace(OriginalTitle);
    }

    public void SetDescription(string description)
    {
        description = Guard.Against.NullOrWhiteSpace(description);
        Guard.Against.InvalidInput(description, nameof(description),
            _ => description.Length < MovieConst.DescriptionMaxLength,
            $"Description cannot exceed {MovieConst.DescriptionMaxLength} characters");

        Description = description.Trim();
    }

    public bool HasDescription()
    {
        return !string.IsNullOrWhiteSpace(Description);
    }

    public string GetShortDescription(int maxLength = 100)
    {
        if (string.IsNullOrWhiteSpace(Description))
            return "No description available";

        Guard.Against.NullOrWhiteSpace(Description);
        return Description.Length <= maxLength
            ? Description
            : Description[..maxLength] + "...";
    }

    // Duration Helper Methods
    public void UpdateDuration(Duration newDuration)
    {
        Duration = Guard.Against.Null(newDuration);
    }

    public void UpdateDuration(int minutes)
    {
        Duration = new Duration(minutes);
    }

    public void UpdateDuration(int hours, int minutes)
    {
        Duration = Duration.FromHoursAndMinutes(hours, minutes);
    }

    public string GetDurationInfo()
    {
        string info = Duration.GetFormattedDuration();

        if (Duration.IsShortMovie())
            info += " (Short Film)";
        else if (Duration.IsLongMovie())
            info += " (Extended Length)";

        return info;
    }

    // Showing Status Management
    public void StartShowing(DateTime? startDate = null)
    {
        DateTime proposedStartDate = startDate ?? DomainClock.UtcNow;


        Guard.Against.InvalidInput(proposedStartDate, nameof(startDate), _ => CanStartShowingOn(proposedStartDate),
            $"Movie cannot start showing on {proposedStartDate:yyyy-MM-dd}. Earliest allowed date is {EarliestShowingDate:yyyy-MM-dd}");

        ShowingStartDate = proposedStartDate;
        AddDomainEvent(new MovieShowingStartedEvent(Id, Title, ShowingStartDate.Value));
    }

    public void EndShowing(DateTime? endDate = null)
    {
        ShowingEndDate = endDate ?? DomainClock.UtcNow;
        AddDomainEvent(new MovieShowingEndedEvent(Id, Title, ShowingEndDate.Value));
    }


    // Query Methods
    public string GetShowingAvailabilityStatus()
    {
        if (!EarliestShowingDate.HasValue)
            return "Available for immediate showing";

        if (DomainClock.UtcNow.Date >= EarliestShowingDate.Value)
            return "Available for showing";

        int daysRemaining = GetDaysUntilEarliestShowing();
        return $"Available for showing in {daysRemaining} days ({EarliestShowingDate:MMM dd, yyyy})";
    }

    public bool IsShowingOn(DateTime date)
    {
        if (!ShowingStartDate.HasValue)
            return false;

        DateTime checkDate = date.Date;
        return checkDate >= ShowingStartDate.Value &&
               (!ShowingEndDate.HasValue || checkDate <= ShowingEndDate.Value);
    }

    public bool WillBeShowingInPeriod(DateTime startDate, DateTime endDate)
    {
        if (!ShowingStartDate.HasValue)
            return false;

        DateTime movieStart = ShowingStartDate.Value;
        DateTime movieEnd = ShowingEndDate ?? DateTime.MaxValue.Date;

        return movieStart <= endDate.Date && movieEnd >= startDate.Date;
    }
}