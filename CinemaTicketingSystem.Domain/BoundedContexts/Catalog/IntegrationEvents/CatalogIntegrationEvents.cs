#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Catalog.IntegrationEvents;

// Published contracts between bounded contexts. Primitive values only, so a change in the domain model
// of the publisher cannot silently break a consumer.

/// <summary>Catalog -> Scheduling: a hall was added to a cinema. Seats are seat codes ("A:1").</summary>
public record CinemaHallCreatedIntegrationEvent(
    Guid HallId,
    int SupportedTechnologies,
    short SeatCount,
    string[] Seats) : IIntegrationEvent;

/// <summary>Catalog -> Scheduling: a movie was added to the catalogue.</summary>
public record MovieCreatedIntegrationEvent(
    Guid MovieId,
    double DurationMinutes,
    int SupportedTechnology,
    DateOnly? EarliestScreeningDate) : IIntegrationEvent;
