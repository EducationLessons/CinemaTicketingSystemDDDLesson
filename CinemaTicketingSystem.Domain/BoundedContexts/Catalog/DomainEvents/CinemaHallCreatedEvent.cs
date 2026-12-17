#region

using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Catalog.DomainEvents;

public record CinemaHallCreatedEvent(
    Guid HallId,
    ScreeningTechnology hallTechnology,
    short SeatCount,
    SeatLayout Seats) : IDomainEvent;
