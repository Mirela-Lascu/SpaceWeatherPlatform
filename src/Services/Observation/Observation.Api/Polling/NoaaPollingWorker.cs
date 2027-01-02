using Microsoft.Extensions.Options;
using Observation.Api.Noaa;
using Observation.Core;

namespace Observation.Api.Polling;

/// <summary>
/// Downloads each kind of data at its own interval. They run independently, so a problem with one file
/// does not stop the others.
/// </summary>
internal sealed class NoaaPollingWorker(
    IServiceScopeFactory scopes,
    IOptions<NoaaOptions> options,
    ILogger<NoaaPollingWorker> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        return Task.WhenAll(
            PollAsync("solar wind", settings.SolarWindInterval, service => service.IngestSolarWindAsync, stoppingToken),
            PollAsync("Kp index", settings.DefaultInterval, service => service.IngestKpIndexAsync, stoppingToken),
            PollAsync("Kp forecast", settings.DefaultInterval, service => service.IngestKpForecastAsync, stoppingToken),
            PollAsync("NOAA alerts", settings.DefaultInterval, service => service.IngestNoaaAlertsAsync, stoppingToken));
    }

    private async Task PollAsync(
        string name,
        TimeSpan interval,
        Func<ObservationIngestionService, Func<CancellationToken, Task<int>>> chooseIngestion,
        CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<ObservationIngestionService>();
                var count = await chooseIngestion(service)(stoppingToken);
                logger.LogInformation("{Name}: {Count} new or changed records", name, count);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "{Name}: could not be updated. Next attempt in {Interval}", name, interval);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
