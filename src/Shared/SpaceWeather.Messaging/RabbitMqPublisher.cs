using RabbitMQ.Client;
using SpaceWeather.Contracts.Events;

namespace SpaceWeather.Messaging;

/// <summary>
/// Sends messages to RabbitMQ. When a method returns, the broker has stored the message in a queue;
/// otherwise the method throws, and the caller keeps the message.
/// </summary>
internal sealed class RabbitMqPublisher(RabbitMqConnection connection) : IAsyncDisposable
{
    private static readonly CreateChannelOptions WithConfirmations = new(
        publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);

    // A channel must not be used by several threads at the same time.
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IChannel? _channel;

    /// <summary>Publishes an event to every service that wants it.</summary>
    public Task PublishEventAsync(
        string routingKey, string messageId, ReadOnlyMemory<byte> body, CancellationToken cancellationToken) =>
        SendAsync(EventRouting.Exchange, routingKey, CreateProperties(messageId), body, cancellationToken);

    /// <summary>Puts a message directly in one queue.</summary>
    public Task SendToQueueAsync(
        string queue, string? messageId, ReadOnlyMemory<byte> body, CancellationToken cancellationToken,
        IDictionary<string, object?>? headers = null, TimeSpan? waitingTime = null)
    {
        var properties = CreateProperties(messageId);
        properties.Headers = headers;
        if (waitingTime is { } time)
        {
            properties.Expiration = ((long)time.TotalMilliseconds).ToString();
        }

        // The exchange with the empty name delivers to the queue named by the routing key.
        return SendAsync(string.Empty, queue, properties, body, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }

        _lock.Dispose();
    }

    private static BasicProperties CreateProperties(string? messageId)
    {
        var properties = new BasicProperties { ContentType = "application/json", Persistent = true };
        if (messageId is not null)
        {
            properties.MessageId = messageId;
        }

        return properties;
    }

    private async Task SendAsync(
        string exchange, string routingKey, BasicProperties properties, ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_channel is not { IsOpen: true })
            {
                if (_channel is not null)
                {
                    await _channel.DisposeAsync();
                    _channel = null;
                }

                var channel = await connection.OpenChannelAsync(WithConfirmations, cancellationToken);
                _channel = channel;
                await ServiceQueues.DeclareExchangeAsync(channel, cancellationToken);
            }

            // "mandatory": if no queue wants the message, the broker returns it instead of dropping it.
            await _channel.BasicPublishAsync(
                exchange, routingKey, mandatory: true, properties, body, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }
}
