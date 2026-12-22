#region

using System.Reflection;
using System.Text.Json;
using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.Events;
using CinemaTicketingSystem.Infrastructure.Messaging.EventFeed;
using CinemaTicketingSystem.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

public static class MessagingServiceCollectionExtensions
{
    /// <summary>Integration events: RabbitMQ bus, the outbox publisher and the queue consumer.</summary>
    public static IServiceCollection AddRabbitMqMessaging(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<IOutboxSignal, OutboxSignal>();
        services.AddEventFeed();
        services.AddScoped<IIntegrationEventBus, IntegrationEventBus>();
        services.AddHostedService<RabbitMqConsumerHostedService>();
        services.AddHostedService<OutboxPublisherHostedService>();

        return services;
    }

    /// <summary>
    ///     Subscribes a handler to an integration event. A second handler of the same event needs a
    ///     <paramref name="subscriber" /> name: it gets its own queue, so both handlers receive every message.
    /// </summary>
    public static IServiceCollection AddIntegrationEventHandler<TEvent, THandler>(this IServiceCollection services,
        string? subscriber = null)
        where TEvent : class, IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
    {
        services.AddScoped<THandler>();
        services.GetOrAddEventListenerCatalog().Add(EventKind.Integration, typeof(TEvent), typeof(THandler));
        services.AddSingleton(new IntegrationEventSubscription(typeof(TEvent),
            async (serviceProvider, body, cancellationToken) =>
            {
                TEvent message = JsonSerializer.Deserialize<TEvent>(body.Span, IntegrationEventSerializer.Options) ??
                                 throw new JsonException($"Message body of {typeof(TEvent).Name} is empty.");

                THandler handler = serviceProvider.GetRequiredService<THandler>();
                await handler.HandleAsync(message, cancellationToken);

                return typeof(THandler).Name;
            }, subscriber));

        return services;
    }

    /// <summary>
    ///     Domain events: the in-process dispatcher plus every <see cref="IDomainEventHandler{TEvent}" /> found in
    ///     the given assemblies.
    /// </summary>
    public static IServiceCollection AddDomainEventDispatching(this IServiceCollection services,
        params Assembly[] handlerAssemblies)
    {
        services.AddScoped<IDomainEventMediator, DomainEventDispatcher>();

        IEnumerable<(Type Handler, Type Contract)> handlers =
            from type in handlerAssemblies.SelectMany(assembly => assembly.GetTypes())
            where type is { IsClass: true, IsAbstract: false }
            from contract in type.GetInterfaces()
            where contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)
            select (type, contract);

        EventListenerCatalog catalog = services.GetOrAddEventListenerCatalog();
        foreach ((Type handler, Type contract) in handlers)
        {
            services.AddScoped(contract, handler);
            catalog.Add(EventKind.Domain, contract.GetGenericArguments()[0], handler);
        }

        return services;
    }

    /// <summary>The live event feed the web app shows; every capture point writes to this one instance.</summary>
    public static IServiceCollection AddEventFeed(this IServiceCollection services)
    {
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IEventFeed))) return services;

        EventListenerCatalog catalog = services.GetOrAddEventListenerCatalog();
        services.AddSingleton<IEventFeed>(new InMemoryEventFeed(catalog));
        return services;
    }

    /// <summary>The one catalog of listeners, shared by every registration call.</summary>
    private static EventListenerCatalog GetOrAddEventListenerCatalog(this IServiceCollection services)
    {
        if (services.FirstOrDefault(descriptor => descriptor.ServiceType == typeof(EventListenerCatalog))
                ?.ImplementationInstance is EventListenerCatalog existing)
            return existing;

        EventListenerCatalog catalog = new();
        services.AddSingleton(catalog);
        return catalog;
    }
}
