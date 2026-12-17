#region

using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;

/// <summary>The first and the last day a scheduled show is screened; it plays once on every day in between.</summary>
public class ScreeningPeriod : ValueObject
{
    /// <summary>How long a show runs when the request names no last screening date.</summary>
    public const int DefaultRunDays = 30;

    protected ScreeningPeriod()
    {
    }

    public ScreeningPeriod(DateOnly firstScreeningDate, DateOnly lastScreeningDate)
    {
        if (lastScreeningDate < firstScreeningDate)
            throw new ArgumentException("The last screening date must not be before the first.",
                nameof(lastScreeningDate));

        FirstScreeningDate = firstScreeningDate;
        LastScreeningDate = lastScreeningDate;
    }

    public DateOnly FirstScreeningDate { get; private set; }
    public DateOnly LastScreeningDate { get; private set; }

    public static ScreeningPeriod StartingOn(DateOnly firstScreeningDate)
    {
        return new ScreeningPeriod(firstScreeningDate, firstScreeningDate.AddDays(DefaultRunDays - 1));
    }

    public static ScreeningPeriod StartingToday()
    {
        return StartingOn(DomainClock.Today);
    }

    public bool Contains(DateOnly date)
    {
        return date >= FirstScreeningDate && date <= LastScreeningDate;
    }

    public bool Overlaps(ScreeningPeriod other)
    {
        return FirstScreeningDate <= other.LastScreeningDate && other.FirstScreeningDate <= LastScreeningDate;
    }

    public override string ToString()
    {
        return $"{FirstScreeningDate:yyyy-MM-dd} - {LastScreeningDate:yyyy-MM-dd}";
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return FirstScreeningDate;
        yield return LastScreeningDate;
    }
}
