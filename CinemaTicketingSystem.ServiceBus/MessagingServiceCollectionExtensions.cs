#region

using System.Text.Json;
using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

public static class MessagingServiceCollectionExtensions
{
    public static IServiceCollection AddRabbitMqMessaging(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddSingleton<RabbitMqConnection>();
        services.AddScoped<IIntegrationEventBus, IntegrationEventBus>();
        services.AddHostedService<RabbitMqConsumerHostedService>();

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

                await serviceProvider.GetRequiredService<IIntegrationEventHandler<TEvent>>()
                    .HandleAsync(message, cancellationToken);
            }));

        return services;
    }
}
