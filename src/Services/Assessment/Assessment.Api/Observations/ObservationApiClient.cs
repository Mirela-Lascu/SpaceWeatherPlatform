using System.Net.Http.Json;
using Assessment.Core;
using SpaceWeather.Contracts;
using SpaceWeather.Contracts.Rest;

namespace Assessment.Api.Observations;

/// <summary>Calls the REST API of Observation, as described in contracts/openapi/observation.yaml.</summary>
internal sealed class ObservationApiClient(HttpClient http) : IObservationClient
{
    public async Task<SpaceWeatherData> GetDataAsync(CancellationToken cancellationToken)
    {
        // An observed Kp counts for 6 hours and the solar wind for 1 hour and 15 minutes.
        // NOAA warnings usually end within a day.
        var readings = GetAsync<KpReadingResponse>("kp-index?hours=6", cancellationToken);
        var forecast = GetAsync<KpForecastEntryResponse>("kp-forecast", cancellationToken);
        var solarWind = GetAsync<SolarWindSampleResponse>("solar-wind?hours=2", cancellationToken);
        var alerts = GetAsync<NoaaAlertResponse>("noaa-alerts?hours=48", cancellationToken);
        await Task.WhenAll(readings, forecast, solarWind, alerts);

        return new SpaceWeatherData(
            MergeKp(await readings, await forecast),
            [.. (await solarWind).Select(sample => new SolarWindSample(sample.Time, sample.Bz, sample.Speed))],
            [.. (await alerts).Select(alert => new NoaaAlert(alert.ProductId, alert.ValidUntil))]);
    }

    /// <summary>A period can be in both files. The final value is better than the one in the forecast.</summary>
    private static List<KpValue> MergeKp(
        IReadOnlyList<KpReadingResponse> readings, IReadOnlyList<KpForecastEntryResponse> forecast)
    {
        var final = readings.Select(reading => new KpValue(reading.Time, reading.Kp, KpStatus.Observed)).ToList();
        var others = forecast
            .Where(entry => final.All(value => value.Start != entry.Time))
            .Select(entry => new KpValue(entry.Time, entry.Kp, Convert(entry.Status)));
        return [.. final, .. others];
    }

    private async Task<IReadOnlyList<TItem>> GetAsync<TItem>(string path, CancellationToken cancellationToken)
    {
        var list = await http.GetFromJsonAsync<ListResponse<TItem>>(
            "api/observations/" + path, ContractJson.Options, cancellationToken);
        return list?.Items ?? throw new HttpRequestException($"Observation returned no content for {path}.");
    }

    private static KpStatus Convert(KpForecastStatus status) => status switch
    {
        KpForecastStatus.Observed => KpStatus.Observed,
        KpForecastStatus.Estimated => KpStatus.Estimated,
        KpForecastStatus.Predicted => KpStatus.Predicted,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}
