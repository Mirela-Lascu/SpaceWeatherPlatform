using System.Text.Json;
using SpaceWeather.Contracts;
using SpaceWeather.Contracts.Events;

namespace SpaceWeather.Messaging;

/// <summary>An event that is saved but not sent yet. The row is deleted after RabbitMQ confirms the event.</summary>
public sealed class OutboxMessage
{
    // For EF Core.
    private OutboxMessage()
    {
    }

    /// <summary>Gives the order of sending.</summary>
    public long Id { get; private set; }

    public Guid MessageId { get; private set; }

    public string RoutingKey { get; private set; } = string.Empty;

    /// <summary>The complete message as JSON.</summary>
    public string Body { get; private set; } = string.Empty;

    internal static OutboxMessage Create<TEvent>(TEvent data, DateTimeOffset occurredAt) where TEvent : IEvent
    {
        var envelope = EventEnvelope.Create(data, occurredAt);
        return new OutboxMessage
        {
            MessageId = envelope.MessageId,
            RoutingKey = EventRouting.KeyFor<TEvent>(),
            Body = JsonSerializer.Serialize(envelope, ContractJson.Options),
        };
    }
}
