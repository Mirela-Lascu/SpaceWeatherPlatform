namespace SpaceWeather.Contracts.Events;

/// <summary>The content of an event. The type and version come from contracts/events/.</summary>
public interface IEvent
{
    static abstract string Type { get; }

    static abstract int Version { get; }
}
