#region

using System.Reflection;
using System.Text.Json;
using CinemaTicketingSystem.Application.Contracts.Contracts;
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
        services.AddScoped<IIntegrationEventBus, IntegrationEventBus>();
        services.AddHostedService<RabbitMqConsumerHostedService>();
        services.AddHostedService<OutboxPublisherHostedService>();

        return services;
    }

    public static IServiceCollection AddIntegrationEventHandler<TEvent, THandler>(this IServiceCollection services)
        where TEvent : class, IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
    {
        services.AddScoped<IIntegrationEventHandler<TEvent>, THandler>();
        services.AddSingleton(new IntegrationEventSubscription(typeof(TEvent),
            async (serviceProvider, body, cancellationToken) =>
            {
                TEvent message = JsonSerializer.Deserialize<TEvent>(body.Span, IntegrationEventSerializer.Options) ??
                                 throw new JsonException($"Message body of {typeof(TEvent).Name} is empty.");

                IIntegrationEventHandler<TEvent> handler =
                    serviceProvider.GetRequiredService<IIntegrationEventHandler<TEvent>>();
                await handler.HandleAsync(message, cancellationToken);

                return handler.GetType().Name;
            }));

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

        foreach ((Type handler, Type contract) in handlers) services.AddScoped(contract, handler);

        return services;
    }
}
