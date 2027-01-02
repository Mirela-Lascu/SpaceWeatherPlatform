using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Observation.Api.Controllers;
using Observation.Api.Persistence;
using Observation.Core;
using Observation.Core.Parsing;
using SpaceWeather.Contracts;
using SpaceWeather.Contracts.Rest;
using SpaceWeather.Messaging;
using Testcontainers.PostgreSql;

namespace Integration.Tests.Observations;

/// <summary>
/// Runs the complete Observation service with a real PostgreSQL. NOAA is replaced by saved files, and the
/// clock by the time at which they were saved. There is no RabbitMQ, so the events stay in the outbox.
/// </summary>
public sealed class ObservationServiceTests(ObservationServiceTests.Postgres postgres)
    : IClassFixture<ObservationServiceTests.Postgres>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Worker_stores_noaa_data_and_rest_returns_it()
    {
        await using var service = new Service(postgres.NewDatabase());

        await service.WaitForEventsAsync(4);

        // The file has five values, but two of them are older than 7 days.
        var kp = await service.GetAsync<KpReadingResponse>("kp-index?hours=168");
        Assert.Equal(3, kp.Count);
        Assert.Equal(5.67, kp[^1].Kp);

        // The periods of 12:00 and earlier started more than 6 hours ago.
        var forecast = await service.GetAsync<KpForecastEntryResponse>("kp-forecast");
        Assert.Equal([15, 18, 21, 0, 3], forecast.Select(entry => entry.Time.Hour));
        Assert.Equal(KpForecastStatus.Estimated, forecast[1].Status);

        Assert.Equal(4, (await service.GetAsync<SolarWindSampleResponse>("solar-wind")).Count);
        Assert.Equal(2, (await service.GetAsync<SolarWindSampleResponse>("solar-wind?hours=1")).Count);

        var alert = (await service.GetAsync<NoaaAlertResponse>("noaa-alerts"))[^1];
        Assert.Equal("K05W", alert.ProductId);
        Assert.Equal(new DateTimeOffset(2026, 12, 30, 6, 0, 0, TimeSpan.Zero), alert.ValidUntil);
    }

    [Fact]
    public async Task Same_files_again_store_nothing_and_send_no_event()
    {
        await using var service = new Service(postgres.NewDatabase());
        await service.WaitForEventsAsync(4);

        var changes = await service.IngestAsync(async ingestion =>
            await ingestion.IngestKpIndexAsync(Cancellation) + await ingestion.IngestKpForecastAsync(Cancellation)
            + await ingestion.IngestSolarWindAsync(Cancellation) + await ingestion.IngestNoaaAlertsAsync(Cancellation));

        Assert.Equal(0, changes);
        Assert.Equal(4, (await service.EventsAsync()).Count);
    }

    [Fact]
    public async Task Corrected_value_replaces_the_old_one_and_sends_one_event()
    {
        await using var service = new Service(postgres.NewDatabase());
        await service.WaitForEventsAsync(4);

        service.Noaa.Edit(NoaaFile.KpForecast, text => text.Replace(
            "\"kp\": 5.33, \"observed\": \"estimated\"", "\"kp\": 6.0, \"observed\": \"observed\""));
        var changes = await service.IngestAsync(ingestion => ingestion.IngestKpForecastAsync(Cancellation));

        Assert.Equal(1, changes);
        var entry = (await service.GetAsync<KpForecastEntryResponse>("kp-forecast"))[2];
        Assert.Equal(6.0, entry.Kp);
        Assert.Equal(KpForecastStatus.Observed, entry.Status);
        var events = await service.EventsAsync();
        Assert.Equal(5, events.Count);
        Assert.Contains("\"datasets\":[\"kpForecast\"]", events[^1]);
    }

    [Fact]
    public async Task Unreadable_file_changes_nothing_and_does_not_stop_the_others()
    {
        await using var service = new Service(postgres.NewDatabase());
        service.Noaa.Edit(NoaaFile.KpIndex, _ => "<html>Service unavailable</html>");

        await service.WaitForEventsAsync(3);

        await Assert.ThrowsAsync<NoaaFormatException>(
            () => service.IngestAsync(ingestion => ingestion.IngestKpIndexAsync(Cancellation)));
        Assert.Empty(await service.GetAsync<KpReadingResponse>("kp-index?hours=168"));
        Assert.Equal(4, (await service.GetAsync<SolarWindSampleResponse>("solar-wind")).Count);
    }

    [Fact]
    public async Task Missing_connection_string_stops_the_startup()
    {
        await using var service = new Service(connectionString: string.Empty);

        var error = Assert.Throws<InvalidOperationException>(() => service.CreateClient());

        Assert.Contains("ConnectionStrings:Observation", error.Message);
    }

    public sealed class Postgres : IAsyncLifetime
    {
        private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

        public async ValueTask InitializeAsync() => await _container.StartAsync();

        public ValueTask DisposeAsync() => _container.DisposeAsync();

        /// <summary>A name that no other test uses. The migration creates the database.</summary>
        public string NewDatabase() =>
            new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = $"test_{Guid.NewGuid():N}" }
                .ConnectionString;
    }

    private sealed class Service(string connectionString) : WebApplicationFactory<ObservationsController>
    {
        public SavedNoaaFiles Noaa { get; } = new();

        public async Task<IReadOnlyList<TItem>> GetAsync<TItem>(string path) =>
            (await CreateClient().GetFromJsonAsync<ListResponse<TItem>>(
                "/api/observations/" + path, ContractJson.Options, Cancellation))!.Items;

        public async Task<int> IngestAsync(Func<ObservationIngestionService, Task<int>> action)
        {
            await using var scope = Services.CreateAsyncScope();
            return await action(scope.ServiceProvider.GetRequiredService<ObservationIngestionService>());
        }

        /// <summary>The saved events as JSON, in order.</summary>
        public async Task<List<string>> EventsAsync()
        {
            await using var scope = Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ObservationDbContext>().Set<OutboxMessage>()
                .OrderBy(message => message.Id).Select(message => message.Body).ToListAsync(Cancellation);
        }

        public Task WaitForEventsAsync(int count) =>
            Messaging.Eventually.BecomesTrueAsync(async () => (await EventsAsync()).Count == count, $"{count} events are saved");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:Observation", connectionString);
            builder.UseSetting("RabbitMq:Host", "127.0.0.1");
            builder.UseSetting("RabbitMq:Port", "1"); // Nothing listens here.
            builder.UseSetting("RabbitMq:User", "not-used");
            builder.UseSetting("RabbitMq:Password", "not-used");
            builder.UseSetting("Logging:LogLevel:Default", "None");
            builder.ConfigureTestServices(services =>
            {
                services.Replace(ServiceDescriptor.Singleton<INoaaClient>(Noaa));
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FixedClock()));
            });
        }
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 30, 18, 52, 0, TimeSpan.Zero);
    }

    private sealed class SavedNoaaFiles : INoaaClient
    {
        private readonly Dictionary<NoaaFile, byte[]> _files = new()
        {
            [NoaaFile.KpIndex] = Read("noaa-planetary-k-index.json"),
            [NoaaFile.KpForecast] = Read("noaa-planetary-k-index-forecast.json"),
            [NoaaFile.MagneticField] = Read("rtsw_mag_1m.json"),
            [NoaaFile.SolarWind] = Read("rtsw_wind_1m.json"),
            [NoaaFile.Alerts] = Read("alerts.json"),
        };

        public Task<byte[]> DownloadAsync(NoaaFile file, CancellationToken cancellationToken) =>
            Task.FromResult(_files[file]);

        public void Edit(NoaaFile file, Func<string, string> change)
        {
            var before = Encoding.UTF8.GetString(_files[file]);
            var after = change(before);
            Assert.NotEqual(before, after);
            _files[file] = Encoding.UTF8.GetBytes(after);
        }

        private static byte[] Read(string name) =>
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
    }
}
