namespace Observation.Api.Noaa;

/// <summary>Where the NOAA files are and how often they are downloaded.</summary>
public sealed class NoaaOptions
{
    public Uri BaseUrl { get; set; } = new("https://services.swpc.noaa.gov/");

    /// <summary>Solar wind changes every minute and can warn about a storm within the hour.</summary>
    public TimeSpan SolarWindInterval { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>For Kp, its forecast and the alerts.</summary>
    public TimeSpan DefaultInterval { get; set; } = TimeSpan.FromMinutes(5);

    internal bool IsValid() =>
        BaseUrl.IsAbsoluteUri && SolarWindInterval > TimeSpan.Zero && DefaultInterval > TimeSpan.Zero;
}
