#region

using Microsoft.Extensions.Options;
using RabbitMQ.Client;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Messaging;

/// <summary>
///     Owns the single, long-lived RabbitMQ connection of the application. Channels are created from it on demand.
/// </summary>
public sealed class RabbitMqConnection(IOptions<RabbitMqOptions> options) : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public RabbitMqOptions Options { get; } = options.Value;

    public async ValueTask<IConnection> GetAsync(CancellationToken cancellationToken = default)
    {
        // The client recovers a dropped connection by itself, so an existing instance is always reused.
        if (_connection is not null) return _connection;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is not null) return _connection;

            ConnectionFactory factory = new()
            {
                HostName = Options.HostName,
                Port = Options.Port,
                UserName = Options.UserName,
                Password = Options.Password,
                VirtualHost = Options.VirtualHost,
                ClientProvidedName = "cinema-ticketing-system"
            };

            IConnection connection = await factory.CreateConnectionAsync(cancellationToken);

            await using (IChannel channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken))
            {
                await channel.ExchangeDeclareAsync(Options.ExchangeName, ExchangeType.Direct, true,
                    cancellationToken: cancellationToken);
            }

            _connection = connection;
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null) await _connection.DisposeAsync();
        _lock.Dispose();
    }
}
