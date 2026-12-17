namespace CinemaTicketingSystem.Application.Contracts.Contracts;

/// <summary>Thrown by the unit of work when a unique index rejects the change (two requests raced for the same row).</summary>
public class UniqueConstraintViolationException(Exception innerException)
    : Exception("A unique constraint was violated.", innerException);
