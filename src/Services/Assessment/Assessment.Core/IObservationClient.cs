namespace Assessment.Core;

/// <summary>Reads the newest measurements from the service that owns them.</summary>
public interface IObservationClient
{
    Task<SpaceWeatherData> GetDataAsync(CancellationToken cancellationToken);
}
