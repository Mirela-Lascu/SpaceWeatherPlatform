using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace SpaceWeather.Messaging;

/// <summary>The one connection of this service to RabbitMQ. It is opened again when it is lost.</summary>
internal sealed class RabbitMqConnection(IOptions<MessagingOptions> options) : IAsyncDisposable
{
    private readonly ConnectionFactory _factory = new()
    {
        HostName = options.Value.Host,
        Port = options.Value.Port,
        UserName = options.Value.User,
        Password = options.Value.Password,

        // The library can reconnect by itself, but not at startup and not after every error.
        // The workers already try again after any failure, so there is only one mechanism to understand.
        AutomaticRecoveryEnabled = false,
    };

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public async Task<IChannel> OpenChannelAsync(CreateChannelOptions? channelOptions, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is not { IsOpen: true })
            {
                if (_connection is not null)
                {
                    await _connection.DisposeAsync();
                    _connection = null;
                }

                _connection = await _factory.CreateConnectionAsync(cancellationToken);
            }

            return await _connection.CreateChannelAsync(channelOptions, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _lock.Dispose();
    }
}
