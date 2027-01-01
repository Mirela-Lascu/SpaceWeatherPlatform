using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client.Exceptions;

namespace SpaceWeather.Messaging;

/// <summary>Worker that sends the saved events to RabbitMQ.</summary>
internal sealed class OutboxPublisher(
    IServiceScopeFactory scopes,
    RabbitMqPublisher publisher,
    IOptions<MessagingOptions> options,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    private const int BatchSize = 100;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var pause = options.Value.OutboxInterval;
            try
            {
                var unwanted = await PublishWaitingAsync(stoppingToken);
                if (unwanted > 0)
                {
                    logger.LogWarning("{Count} events stay in the outbox: no queue receives them yet", unwanted);
                    pause = options.Value.ReconnectDelay;
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not publish the outbox. The events stay saved and are tried again");
                pause = options.Value.ReconnectDelay;
            }

            await Task.Delay(pause, stoppingToken);
        }
    }

    /// <summary>Sends all waiting events in order. Returns how many were not wanted by any queue.</summary>
    private async Task<int> PublishWaitingAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredService<DbContext>().Set<OutboxMessage>();

        var unwanted = 0;
        var lastId = 0L;
        while (true)
        {
            var batch = await outbox.AsNoTracking()
                .Where(message => message.Id > lastId)
                .OrderBy(message => message.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            foreach (var message in batch)
            {
                lastId = message.Id;
                try
                {
                    await publisher.PublishEventAsync(
                        message.RoutingKey, message.MessageId.ToString(), Encoding.UTF8.GetBytes(message.Body),
                        cancellationToken);
                }
                catch (PublishException exception) when (exception.IsReturn)
                {
                    // For example, the consuming service has never started. Other events can still be sent.
                    unwanted++;
                    continue;
                }

                // A crash before this line sends the event twice. Consumers skip the second one by its ID.
                await outbox.Where(sent => sent.Id == message.Id).ExecuteDeleteAsync(cancellationToken);
            }

            if (batch.Count < BatchSize)
            {
                return unwanted;
            }
        }
    }
}
