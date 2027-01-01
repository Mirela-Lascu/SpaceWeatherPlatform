namespace SpaceWeather.Contracts.Events;

/// <summary>Observation stored new data. The measurements are read by REST.</summary>
public sealed record ObservationsRecorded(IReadOnlyList<Dataset> Datasets) : IEvent
{
    public static string Type => "observations.recorded";

    public static int Version => 1;
}

public enum Dataset
{
    KpIndex,
    KpForecast,
    SolarWind,
    NoaaAlerts,
}
