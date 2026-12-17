namespace CinemaTicketingSystem.SharedKernel;

/// <summary>
///     The single source of "now" for the domain model. Always UTC. Tests replace it with <see cref="Use" />.
/// </summary>
public static class DomainClock
{
    private static TimeProvider _timeProvider = TimeProvider.System;

    public static DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public static DateOnly Today => DateOnly.FromDateTime(UtcNow);

    public static void Use(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public static void Reset()
    {
        _timeProvider = TimeProvider.System;
    }
}
