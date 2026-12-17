#region

using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

/// <summary>
///     In-process, synchronous dispatcher for domain events: every <see cref="IDomainEventHandler{TEvent}" /> of
///     the event's runtime type runs inside the caller's scope, so inside the caller's transaction.
/// </summary>
public class DomainEventDispatcher(IServiceProvider serviceProvider, ILogger<DomainEventDispatcher> logger)
    : IDomainEventMediator
{
    private static readonly JsonSerializerOptions LogSerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task PublishAsync<T>(T domainEvent, CancellationToken cancellationToken = default)
        where T : IDomainEvent
    {
        // Events are usually published through the IDomainEvent interface, so the runtime type picks the handlers.
        Type eventType = domainEvent.GetType();
        Type handlerType = typeof(IDomainEventHandler<>).MakeGenericType(eventType);
        object[] handlers = serviceProvider.GetServices(handlerType).OfType<object>().ToArray();

        logger.LogInformation("[DomainEvent] {EventName} raised, {HandlerCount} handler(s): {Payload}",
            eventType.Name, handlers.Length, Describe(domainEvent, eventType));

        if (handlers.Length == 0) return;

        MethodInfo handleMethod = handlerType.GetMethod(nameof(IDomainEventHandler<T>.HandleAsync))!;

        foreach (object handler in handlers)
        {
            try
            {
                await (Task)handleMethod.Invoke(handler, [domainEvent, cancellationToken])!;
            }
            catch (TargetInvocationException exception) when (exception.InnerException is not null)
            {
                // A failing handler fails the unit of work; rethrow the real exception, not the reflection wrapper.
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            }

            logger.LogInformation("[DomainEvent] {EventName} handled by {Handler}", eventType.Name,
                handler.GetType().Name);
        }
    }

    /// <summary>JSON for the log: the same on every thread culture, and collections are written out.</summary>
    private static string Describe(IDomainEvent domainEvent, Type eventType)
    {
        try
        {
            return JsonSerializer.Serialize(domainEvent, eventType, LogSerializerOptions);
        }
        catch (Exception exception) when (exception is NotSupportedException or JsonException)
        {
            return domainEvent.ToString() ?? eventType.Name;
        }
    }
}
