#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Issuance.DomainEvents;

/// <summary>An unpaid ticket issuance was cancelled; its seats are free again.</summary>
public record TicketIssuanceCancelledEvent(Guid TicketIssuanceId, Guid CustomerId) : IDomainEvent;
