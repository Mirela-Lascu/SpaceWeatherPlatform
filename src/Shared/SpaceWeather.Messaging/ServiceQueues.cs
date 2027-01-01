using RabbitMQ.Client;
using SpaceWeather.Contracts.Events;

namespace SpaceWeather.Messaging;

/// <summary>The three queues of a consuming service, as described in contracts/README.md.</summary>
internal sealed record ServiceQueues(string Main)
{
    public string Retry => $"{Main}.retry";

    public string DeadLetter => $"{Main}.dead-letter";

    public static Task DeclareExchangeAsync(IChannel channel, CancellationToken cancellationToken) =>
        channel.ExchangeDeclareAsync(
            EventRouting.Exchange, ExchangeType.Topic, durable: true, autoDelete: false,
            cancellationToken: cancellationToken);

    /// <summary>Creates the queues. Nothing changes if they already exist.</summary>
    public async Task DeclareAsync(
        IChannel channel, IEnumerable<string> routingKeys, CancellationToken cancellationToken)
    {
        await DeclareExchangeAsync(channel, cancellationToken);

        // First the queues for failures, so that they exist before the first message arrives.
        await DeclareDeadLetterAsync(channel, cancellationToken);
        await DeclareQueueAsync(channel, Retry, cancellationToken, new Dictionary<string, object?>
        {
            // When a message's waiting time ends, RabbitMQ moves it to the main queue.
            ["x-dead-letter-exchange"] = string.Empty,
            ["x-dead-letter-routing-key"] = Main,
        });
        await DeclareQueueAsync(channel, Main, cancellationToken);

        foreach (var routingKey in routingKeys)
        {
            await channel.QueueBindAsync(
                Main, EventRouting.Exchange, routingKey, cancellationToken: cancellationToken);
        }
    }

    /// <summary>Creates the dead-letter queue if needed. The result says how many messages it has.</summary>
    public Task<QueueDeclareOk> DeclareDeadLetterAsync(IChannel channel, CancellationToken cancellationToken) =>
        DeclareQueueAsync(channel, DeadLetter, cancellationToken);

    private static Task<QueueDeclareOk> DeclareQueueAsync(
        IChannel channel, string name, CancellationToken cancellationToken,
        Dictionary<string, object?>? arguments = null) =>
        channel.QueueDeclareAsync(
            name, durable: true, exclusive: false, autoDelete: false, arguments,
            cancellationToken: cancellationToken);
}
