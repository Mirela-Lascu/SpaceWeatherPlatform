using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SpaceWeather.Contracts;
using SpaceWeather.Contracts.Events;

namespace SpaceWeather.Messaging;

/// <summary>The events a service wants, and the handler of each one.</summary>
public sealed class MessageHandlers
{
    private readonly Dictionary<string, Func<byte[], IncomingMessage>> _readers = [];

    internal IReadOnlyCollection<string> RoutingKeys => _readers.Keys;

    public MessageHandlers Handle<TEvent, THandler>()
        where TEvent : IEvent
        where THandler : IMessageHandler<TEvent>
    {
        _readers.Add(EventRouting.KeyFor<TEvent>(), body =>
        {
            var envelope = Deserialize<TEvent>(body);
            return new IncomingMessage(
                envelope.MessageId,
                (services, cancellationToken) => ActivatorUtilities.CreateInstance<THandler>(services)
                    .HandleAsync(envelope, cancellationToken));
        });
        return this;
    }

    /// <summary>Reads a message and finds its handler. Throws JsonException if that is not possible.</summary>
    internal IncomingMessage Read(byte[] body)
    {
        var envelope = Deserialize<JsonElement>(body);
        return _readers.TryGetValue(EventRouting.Key(envelope.Type, envelope.Version), out var read)
            ? read(body)
            : throw new JsonException($"No handler for {envelope.Type} version {envelope.Version}.");
    }

    private static EventEnvelope<TData> Deserialize<TData>(byte[] body) =>
        JsonSerializer.Deserialize<EventEnvelope<TData>>(body, ContractJson.Options)
        ?? throw new JsonException("The message is empty.");
}

/// <summary>A message that was read successfully, ready to be handled.</summary>
internal sealed record IncomingMessage(Guid Id, Func<IServiceProvider, CancellationToken, Task> HandleAsync);
