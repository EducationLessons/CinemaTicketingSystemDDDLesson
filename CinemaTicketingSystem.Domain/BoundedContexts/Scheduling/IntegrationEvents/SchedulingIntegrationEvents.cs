#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.IntegrationEvents;

/// <summary>
///     Scheduling -> Ticketing: a movie was put on a hall's programme. Carries everything Ticketing needs to sell
///     seats of that show: the daily time, the days it plays, the price and the hall's seat codes ("A:1").
/// </summary>
public record MovieScheduledIntegrationEvent(
    Guid ScheduleId,
    Guid MovieId,
    Guid HallId,
    TimeOnly StartTime,
    TimeOnly EndTime,
    decimal TicketAmount,
    string TicketCurrency,
    string[] HallSeats,
    DateOnly FirstScreeningDate,
    DateOnly LastScreeningDate) : IIntegrationEvent;
