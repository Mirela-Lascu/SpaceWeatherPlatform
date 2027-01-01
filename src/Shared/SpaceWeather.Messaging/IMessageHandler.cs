using SpaceWeather.Contracts.Events;

namespace SpaceWeather.Messaging;

/// <summary>
/// What a service does with an event. It runs in a database transaction together with the
/// processed-message ID: if it throws, its database changes are undone and the message is tried again.
/// Only database changes are undone, so do not send emails or similar from here.
/// </summary>
public interface IMessageHandler<TEvent> where TEvent : IEvent
{
    Task HandleAsync(EventEnvelope<TEvent> message, CancellationToken cancellationToken);
}
