#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Application.Contracts.Contracts;

/// <summary>
///     Stores an integration event in the outbox as part of the current unit of work. It is committed together
///     with the business change and sent to the broker afterwards, so an event is never lost and never published
///     for a change that was rolled back.
/// </summary>
public interface IIntegrationEventOutbox
{
    void Enqueue(IIntegrationEvent integrationEvent);
}
