namespace SpaceWeather.Contracts.Events;

/// <summary>The RabbitMQ names from contracts/README.md.</summary>
public static class EventRouting
{
    public const string Exchange = "space-weather.events";

    public static string KeyFor<TEvent>() where TEvent : IEvent => Key(TEvent.Type, TEvent.Version);

    public static string Key(string type, int version) => $"{type}.v{version}";
}
