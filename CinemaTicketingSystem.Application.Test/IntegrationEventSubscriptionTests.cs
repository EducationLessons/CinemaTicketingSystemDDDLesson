using System.Text.Json;
using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.IntegrationEvents;
using CinemaTicketingSystem.Infrastructure.Messaging;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.WebApi.Host.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaTicketingSystem.Application.Test;

/// <summary>One event, several subscribers: each subscription has its own queue and its own handler.</summary>
public class IntegrationEventSubscriptionTests
{
    private const string QueuePrefix = "cinema-ticketing";

    [Fact]
    public void QueueName_WithoutSubscriber_IsPrefixAndEventName()
    {
        IntegrationEventSubscription subscription = new(typeof(Ping), (_, _, _) => Task.FromResult(string.Empty));

        Assert.Equal("cinema-ticketing.Ping", subscription.QueueName(QueuePrefix));
    }

    [Fact]
    public void QueueName_WithSubscriber_EndsWithTheSubscriberName()
    {
        IntegrationEventSubscription subscription =
            new(typeof(Ping), (_, _, _) => Task.FromResult(string.Empty), "Ticketing");

        Assert.Equal("cinema-ticketing.Ping.Ticketing", subscription.QueueName(QueuePrefix));
    }

    [Fact]
    public async Task TwoHandlersOfOneEvent_EachGetTheMessageThroughItsOwnSubscription()
    {
        ServiceCollection services = new();
        services.AddSingleton<Received>();
        services.AddIntegrationEventHandler<Ping, FirstHandler>();
        services.AddIntegrationEventHandler<Ping, SecondHandler>("Second");

        await using ServiceProvider provider = services.BuildServiceProvider();
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(new Ping("hello"), new JsonSerializerOptions(JsonSerializerDefaults.Web));

        List<string> handledBy = [];
        foreach (IntegrationEventSubscription subscription in provider.GetServices<IntegrationEventSubscription>())
            handledBy.Add(await subscription.DispatchAsync(provider, body, CancellationToken.None));

        Assert.Equal([nameof(FirstHandler), nameof(SecondHandler)], handledBy);
        Assert.Equal(["FirstHandler:hello", "SecondHandler:hello"], provider.GetRequiredService<Received>().Messages);
    }

    [Fact]
    public void Host_SubscribesSchedulingAndTicketingToCatalogsMovieEvent_OnSeparateQueues()
    {
        ServiceCollection services = new();
        services.RegisterServiceBus(new ConfigurationBuilder().Build());

        List<IntegrationEventSubscription> subscriptions = [.. services
            .Where(descriptor => descriptor.ServiceType == typeof(IntegrationEventSubscription))
            .Select(descriptor => (IntegrationEventSubscription)descriptor.ImplementationInstance!)];

        List<string> movieQueues = [.. subscriptions
            .Where(subscription => subscription.EventType == typeof(MovieCreatedIntegrationEvent))
            .Select(subscription => subscription.QueueName(QueuePrefix))];

        Assert.Equal(
            ["cinema-ticketing.MovieCreatedIntegrationEvent", "cinema-ticketing.MovieCreatedIntegrationEvent.Ticketing"],
            movieQueues);

        // No two subscriptions may share a queue: they would compete for the messages.
        List<string> allQueues = [.. subscriptions.Select(subscription => subscription.QueueName(QueuePrefix))];
        Assert.Equal(allQueues.Count, allQueues.Distinct().Count());
    }

    public record Ping(string Text) : IIntegrationEvent;

    public class Received
    {
        public List<string> Messages { get; } = [];
    }

    public class FirstHandler(Received received) : IIntegrationEventHandler<Ping>
    {
        public Task HandleAsync(Ping message, CancellationToken cancellationToken = default)
        {
            received.Messages.Add($"{nameof(FirstHandler)}:{message.Text}");
            return Task.CompletedTask;
        }
    }

    public class SecondHandler(Received received) : IIntegrationEventHandler<Ping>
    {
        public Task HandleAsync(Ping message, CancellationToken cancellationToken = default)
        {
            received.Messages.Add($"{nameof(SecondHandler)}:{message.Text}");
            return Task.CompletedTask;
        }
    }
}
