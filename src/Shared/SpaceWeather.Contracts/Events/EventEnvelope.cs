namespace SpaceWeather.Contracts.Events;

/// <summary>The fields that every event has, as in contracts/events/envelope.schema.json.</summary>
public sealed record EventEnvelope<TData>(
    Guid MessageId,
    string Type,
    int Version,
    DateTimeOffset OccurredAt,
    TData Data);

public static class EventEnvelope
{
    /// <summary>Puts an event in an envelope with a new message ID.</summary>
    public static EventEnvelope<TEvent> Create<TEvent>(TEvent data, DateTimeOffset occurredAt)
        where TEvent : IEvent =>
        new(Guid.CreateVersion7(), TEvent.Type, TEvent.Version, occurredAt, data);
}
