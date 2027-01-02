using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Observation.Core;
using SpaceWeather.Contracts.Rest;

namespace Observation.Api.Controllers;

/// <summary>The endpoints described in contracts/openapi/observation.yaml.</summary>
[ApiController]
[Route("api/observations")]
public sealed class ObservationsController(IObservationRepository repository, TimeProvider clock) : ControllerBase
{
    private const int DefaultHours = 24;
    private const int MaxHours = 168;

    // The current period and the one before it: its final value is published only after it ends.
    private static readonly TimeSpan ForecastHistory = TimeSpan.FromHours(6);

    [HttpGet("kp-index")]
    public async Task<ListResponse<KpReadingResponse>> GetKpIndex(
        [Range(1, MaxHours)] int hours = DefaultHours, CancellationToken cancellationToken = default)
    {
        var readings = await repository.GetKpReadingsAsync(HoursAgo(hours), cancellationToken);
        return new([.. readings.Select(reading => new KpReadingResponse(reading.Time, reading.Kp))]);
    }

    [HttpGet("kp-forecast")]
    public async Task<ListResponse<KpForecastEntryResponse>> GetKpForecast(CancellationToken cancellationToken)
    {
        var forecast = await repository.GetKpForecastAsync(clock.GetUtcNow() - ForecastHistory, cancellationToken);
        return new([.. forecast.Select(entry => new KpForecastEntryResponse(entry.Time, entry.Kp, Convert(entry.Status)))]);
    }

    [HttpGet("solar-wind")]
    public async Task<ListResponse<SolarWindSampleResponse>> GetSolarWind(
        [Range(1, MaxHours)] int hours = DefaultHours, CancellationToken cancellationToken = default)
    {
        var samples = await repository.GetSolarWindAsync(HoursAgo(hours), cancellationToken);
        return new([.. samples.Select(sample => new SolarWindSampleResponse(
            sample.Time, sample.Bz, sample.Bt, sample.Speed, sample.Density))]);
    }

    [HttpGet("noaa-alerts")]
    public async Task<ListResponse<NoaaAlertResponse>> GetNoaaAlerts(
        [Range(1, MaxHours)] int hours = DefaultHours, CancellationToken cancellationToken = default)
    {
        var alerts = await repository.GetNoaaAlertsAsync(HoursAgo(hours), cancellationToken);
        return new([.. alerts.Select(alert => new NoaaAlertResponse(
            alert.ProductId, alert.IssuedAt, alert.ValidUntil, alert.Message))]);
    }

    private DateTimeOffset HoursAgo(int hours) => clock.GetUtcNow().AddHours(-hours);

    // The domain and the contract have separate types, so one can change without the other.
    private static KpForecastStatus Convert(KpStatus status) => status switch
    {
        KpStatus.Observed => KpForecastStatus.Observed,
        KpStatus.Estimated => KpForecastStatus.Estimated,
        KpStatus.Predicted => KpForecastStatus.Predicted,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}
