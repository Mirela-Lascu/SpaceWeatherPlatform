using Microsoft.Extensions.Logging;

namespace SpaceWeather.Messaging;

/// <summary>Moves the dead letters of this service back to its main queue, after the cause is fixed.</summary>
public sealed class DeadLetterReplayer
{
    private readonly ServiceQueues _queues;
    private readonly RabbitMqConnection _connection;
    private readonly RabbitMqPublisher _publisher;
    private readonly ILogger<DeadLetterReplayer> _logger;

    internal DeadLetterReplayer(
        ServiceQueues queues, RabbitMqConnection connection, RabbitMqPublisher publisher,
        ILogger<DeadLetterReplayer> logger)
    {
        _queues = queues;
        _connection = connection;
        _publisher = publisher;
        _logger = logger;
    }

    /// <summary>
    /// Returns how many messages were moved. Only the messages present at the start are moved, so a
    /// message that fails again at once cannot keep this method running forever.
    /// </summary>
    public async Task<int> ReplayAsync(CancellationToken cancellationToken)
    {
        await using var channel = await _connection.OpenChannelAsync(null, cancellationToken);
        var waiting = (await _queues.DeclareDeadLetterAsync(channel, cancellationToken)).MessageCount;

        var moved = 0;
        while (moved < waiting)
        {
            var message = await channel.BasicGetAsync(_queues.DeadLetter, autoAck: false, cancellationToken);
            if (message is null)
            {
                break; // Someone else took the rest.
            }

            // Same ID and content, but no failure headers: the message gets all its attempts again.
            await _publisher.SendToQueueAsync(
                _queues.Main, message.BasicProperties.MessageId, message.Body, cancellationToken);

            // Delete the dead letter only after its copy is safe. A crash in between leaves two copies
            // with the same ID, and the consumer skips the second one.
            await channel.BasicAckAsync(message.DeliveryTag, multiple: false, cancellationToken);
            moved++;
        }

        _logger.LogInformation("Moved {Count} dead letters back to {Queue}", moved, _queues.Main);
        return moved;
    }
}
