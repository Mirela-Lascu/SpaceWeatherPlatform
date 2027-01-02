using Observation.Core.Parsing;

namespace Observation.Core;

/// <summary>Downloads, reads and stores each kind of data. Every method returns the number of new or changed records.</summary>
public sealed class ObservationIngestionService(INoaaClient noaa, IObservationRepository repository)
{
    public async Task<int> IngestKpIndexAsync(CancellationToken cancellationToken)
    {
        var json = await noaa.DownloadAsync(NoaaFile.KpIndex, cancellationToken);
        return await repository.SaveKpReadingsAsync(KpParser.ParseReadings(json), cancellationToken);
    }

    public async Task<int> IngestKpForecastAsync(CancellationToken cancellationToken)
    {
        var json = await noaa.DownloadAsync(NoaaFile.KpForecast, cancellationToken);
        return await repository.SaveKpForecastAsync(KpParser.ParseForecast(json), cancellationToken);
    }

    public async Task<int> IngestSolarWindAsync(CancellationToken cancellationToken)
    {
        var files = await Task.WhenAll(
            noaa.DownloadAsync(NoaaFile.MagneticField, cancellationToken),
            noaa.DownloadAsync(NoaaFile.SolarWind, cancellationToken));
        return await repository.SaveSolarWindAsync(SolarWindParser.Parse(files[0], files[1]), cancellationToken);
    }

    public async Task<int> IngestNoaaAlertsAsync(CancellationToken cancellationToken)
    {
        var json = await noaa.DownloadAsync(NoaaFile.Alerts, cancellationToken);
        return await repository.SaveNoaaAlertsAsync(NoaaAlertParser.Parse(json), cancellationToken);
    }
}
