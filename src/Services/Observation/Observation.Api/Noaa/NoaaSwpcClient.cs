using Observation.Core;

namespace Observation.Api.Noaa;

/// <summary>Downloads the files from NOAA SWPC.</summary>
internal sealed class NoaaSwpcClient(HttpClient http) : INoaaClient
{
    // The retry policy covers only the start of the answer. This limit also covers a download that stops halfway.
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(1);

    public async Task<byte[]> DownloadAsync(NoaaFile file, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Timeout);
        return await http.GetByteArrayAsync(PathOf(file), limit.Token);
    }

    private static string PathOf(NoaaFile file) => file switch
    {
        NoaaFile.KpIndex => "products/noaa-planetary-k-index.json",
        NoaaFile.KpForecast => "products/noaa-planetary-k-index-forecast.json",
        NoaaFile.MagneticField => "json/rtsw/rtsw_mag_1m.json",
        NoaaFile.SolarWind => "json/rtsw/rtsw_wind_1m.json",
        NoaaFile.Alerts => "products/alerts.json",
        _ => throw new ArgumentOutOfRangeException(nameof(file)),
    };
}
