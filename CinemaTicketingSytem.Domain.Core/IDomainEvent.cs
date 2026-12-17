namespace CinemaTicketingSystem.SharedKernel;

/// <summary>Something that happened inside one bounded context; handled in-process, in the same transaction.</summary>
public interface IDomainEvent;

/// <summary>A fact published to other bounded contexts through the message broker. Carries primitive values only.</summary>
public interface IIntegrationEvent;
