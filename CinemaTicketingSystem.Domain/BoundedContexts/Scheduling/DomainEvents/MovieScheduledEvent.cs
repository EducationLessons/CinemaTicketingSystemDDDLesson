#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.DomainEvents;

public record MovieScheduledEvent(
    Guid ScheduleId,
    Guid MovieId,
    Guid HallId,
    TimeOnly StartTime,
    TimeOnly EndTime,
    decimal TicketAmount,
    string TicketCurrency,
    DateOnly FirstScreeningDate,
    DateOnly LastScreeningDate) : IDomainEvent;
