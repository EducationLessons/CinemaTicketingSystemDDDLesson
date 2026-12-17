namespace CinemaTicketingSystem.Application.Contracts.Contracts;

/// <summary>Thrown by the unit of work when a row changed since it was read (optimistic concurrency).</summary>
public class ConcurrencyConflictException(Exception innerException)
    : Exception("The data was changed by another request.", innerException);
