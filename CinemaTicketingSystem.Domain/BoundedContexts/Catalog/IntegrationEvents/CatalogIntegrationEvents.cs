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

/// <summary>
///     Catalog -> every subscriber (Open Host Service): a movie was added to the catalogue. Catalog publishes one
///     general contract and does not know who consumes it; Scheduling and Ticketing each keep their own copy.
/// </summary>
public record MovieCreatedIntegrationEvent(
    Guid MovieId,
    string Title,
    double DurationMinutes,
    int SupportedTechnology,
    DateOnly? EarliestScreeningDate) : IIntegrationEvent;
