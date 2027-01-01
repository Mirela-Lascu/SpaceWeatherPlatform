using System.Text.Json;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace SpaceWeather.Messaging;

/// <summary>Worker that reads the main queue of the service, one message at a time.</summary>
internal sealed class RabbitMqConsumer(
    ServiceQueues queues,
    MessageHandlers handlers,
    RabbitMqConnection connection,
    RabbitMqPublisher publisher,
    IServiceScopeFactory scopes,
    IOptions<MessagingOptions> options,
    ILogger<RabbitMqConsumer> logger) : BackgroundService
{
    private const string FailedAttemptsHeader = "x-failed-attempts";
    private const string LastErrorHeader = "x-last-error";
    private const int MaxErrorLength = 500;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReadQueueAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // A message that was not acknowledged stays in the queue and is delivered again.
                logger.LogWarning(exception, "Lost the queue {Queue}. Connecting again", queues.Main);
                await Task.Delay(options.Value.ReconnectDelay, stoppingToken);
            }
        }
    }

    /// <summary>Reads messages until the service stops or the connection is lost (then it throws).</summary>
    private async Task ReadQueueAsync(CancellationToken cancellationToken)
    {
        await using var channel = await connection.OpenChannelAsync(null, cancellationToken);
        await queues.DeclareAsync(channel, handlers.RoutingKeys, cancellationToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken);

        // RabbitMQ calls us on its own thread. Passing the messages through this in-memory list
        // keeps all the work, and all the errors, in the loop below.
        var received = Channel.CreateUnbounded<Delivery>();
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, args) =>
        {
            received.Writer.TryWrite(Delivery.From(args));
            return Task.CompletedTask;
        };
        consumer.UnregisteredAsync += (_, _) => Lost("the queue was deleted");
        channel.ChannelShutdownAsync += (_, args) => Lost(args.ReplyText);

        await channel.BasicConsumeAsync(queues.Main, autoAck: false, consumer, cancellationToken);
        logger.LogInformation("Reading the queue {Queue}", queues.Main);

        await foreach (var delivery in received.Reader.ReadAllAsync(cancellationToken))
        {
            await ProcessAsync(delivery, cancellationToken);

            // Only now RabbitMQ deletes the message from the main queue.
            await channel.BasicAckAsync(delivery.Tag, multiple: false, cancellationToken);
        }

        Task Lost(string reason)
        {
            received.Writer.TryComplete(new IOException($"RabbitMQ stopped the delivery: {reason}"));
            return Task.CompletedTask;
        }
    }

    private async Task ProcessAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        IncomingMessage message;
        try
        {
            message = handlers.Read(delivery.Body);
        }
        catch (JsonException exception)
        {
            // Trying again cannot repair a message that is not readable.
            logger.LogError(exception, "Message {MessageId} is not readable. Moved to dead letters", delivery.MessageId);
            await MoveToDeadLettersAsync(delivery, delivery.FailedAttempts, exception, cancellationToken);
            return;
        }

        try
        {
            await HandleOnceAsync(message, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            var failedAttempts = delivery.FailedAttempts + 1;
            if (failedAttempts >= options.Value.MaxAttempts)
            {
                logger.LogError(
                    exception, "Message {MessageId} failed {Attempts} times. Moved to dead letters",
                    message.Id, failedAttempts);
                await MoveToDeadLettersAsync(delivery, failedAttempts, exception, cancellationToken);
            }
            else
            {
                logger.LogWarning(
                    exception, "Message {MessageId} failed (attempt {Attempt}). Trying again in {Delay}",
                    message.Id, failedAttempts, options.Value.RetryDelay);
                await publisher.SendToQueueAsync(
                    queues.Retry, delivery.MessageId, delivery.Body, cancellationToken,
                    FailureHeaders(failedAttempts, exception), options.Value.RetryDelay);
            }
        }
    }

    /// <summary>Saves the message ID and the handler's changes in one transaction, or nothing at all.</summary>
    private async Task HandleOnceAsync(IncomingMessage message, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<DbContext>();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        if (!await ProcessedMessage.TryAddAsync(database, message.Id, cancellationToken))
        {
            logger.LogInformation("Message {MessageId} was already processed. Skipped", message.Id);
            return;
        }

        await message.HandleAsync(scope.ServiceProvider, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private Task MoveToDeadLettersAsync(
        Delivery delivery, int failedAttempts, Exception exception, CancellationToken cancellationToken) =>
        publisher.SendToQueueAsync(
            queues.DeadLetter, delivery.MessageId, delivery.Body, cancellationToken,
            FailureHeaders(failedAttempts, exception));

    private static Dictionary<string, object?> FailureHeaders(int failedAttempts, Exception exception)
    {
        var error = $"{exception.GetType().Name}: {exception.Message}";
        return new Dictionary<string, object?>
        {
            [FailedAttemptsHeader] = failedAttempts,
            [LastErrorHeader] = error.Length <= MaxErrorLength ? error : error[..MaxErrorLength],
        };
    }

    /// <summary>A copy of what we need from RabbitMQ, because its memory is reused after the callback.</summary>
    private sealed record Delivery(ulong Tag, string? MessageId, int FailedAttempts, byte[] Body)
    {
        public static Delivery From(BasicDeliverEventArgs args) => new(
            args.DeliveryTag,
            args.BasicProperties.MessageId,
            args.BasicProperties.Headers?.TryGetValue(FailedAttemptsHeader, out var value) == true && value is int count
                ? count
                : 0,
            args.Body.ToArray());
    }
}
