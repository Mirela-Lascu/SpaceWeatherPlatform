namespace Observation.Core;

/// <summary>Downloads the NOAA files. An interface, so that tests can use saved files.</summary>
public interface INoaaClient
{
    Task<byte[]> DownloadAsync(NoaaFile file, CancellationToken cancellationToken);
}

public enum NoaaFile
{
    KpIndex,
    KpForecast,
    MagneticField,
    SolarWind,
    Alerts,
}
