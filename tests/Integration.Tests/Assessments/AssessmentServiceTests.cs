using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Assessment.Api.Controllers;
using Assessment.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using SpaceWeather.Contracts;
using SpaceWeather.Contracts.Events;
using SpaceWeather.Contracts.Rest;
using static Integration.Tests.Messaging.Eventually;
using Level = SpaceWeather.Contracts.Events.StormLevel;

namespace Integration.Tests.Assessments;

/// <summary>
/// Runs the complete Assessment service with a real PostgreSQL and a real RabbitMQ. Observation is replaced
/// by saved answers. A queue of the test receives the WarningIssued events, as Notification will.
/// </summary>
public sealed class AssessmentServiceTests(Infrastructure infrastructure) : IClassFixture<Infrastructure>
{
    private static readonly DateTimeOffset Now = new(2027, 1, 2, 19, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Drill_creates_exactly_one_warning_issued_event()
    {
        await using var service = await Service.StartAsync(infrastructure);

        using var first = await service.StartDrillAsync(kp: 7.33);
        using var repeat = await service.StartDrillAsync(kp: 7.33);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, repeat.StatusCode);
        var warning = (await first.Content.ReadFromJsonAsync<WarningResponse>(ContractJson.Options, Cancellation))!;
        var message = Assert.Single(await service.WaitForWarningsAsync(1));
        Assert.Equal(Now, message.OccurredAt);
        Assert.Equal(
            new WarningIssued(
                warning.WarningId, SpaceWeather.Contracts.Events.WarningKind.Alert, Level.G3, "Simulated Kp 7.33",
                Now.AddMinutes(15), IsDrill: true),
            message.Data);

        // The drill is in the list, but it is not a storm.
        Assert.Equal(warning, Assert.Single((await service.GetAsync<ListResponse<WarningResponse>>("warnings")).Items));
        using var current = await service.CreateClient().GetAsync("/api/assessments/current", Cancellation);
        Assert.Equal(HttpStatusCode.NotFound, current.StatusCode);
    }

    [Fact]
    public async Task Drills_started_together_create_one_event()
    {
        await using var service = await Service.StartAsync(infrastructure);

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => service.StartDrillAsync(kp: 9)));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await service.WaitForWarningsAsync(1));
    }

    [Fact]
    public async Task Storm_in_the_data_causes_one_real_warning_even_during_a_stronger_drill()
    {
        await using var service = await Service.StartAsync(infrastructure);
        service.Observation.Kp = 5.67;
        using var drill = await service.StartDrillAsync(kp: 9);
        await service.WaitForWarningsAsync(1);

        await service.PublishObservationsRecordedAsync();
        await service.PublishObservationsRecordedAsync(); // Two minutes later: new data, same storm.

        await service.WaitForAssessmentsAsync(2);
        var messages = await service.WaitForWarningsAsync(2);
        Assert.Equal([(Level.G5, true), (Level.G2, false)], messages.Select(message => (message.Data.Level, message.Data.IsDrill)));
        Assert.Equal("Estimated Kp 5.67 for 2 Jan 18:00-21:00 UTC", messages[1].Data.Reason);
        Assert.Equal(Level.G2, (await service.GetAsync<AssessmentResponse>("assessments/current")).CurrentLevel);
    }

    [Fact]
    public async Task Final_kp_replaces_the_value_of_the_same_period_in_the_forecast()
    {
        await using var service = await Service.StartAsync(infrastructure);
        service.Observation.Kp = 9;
        service.Observation.FinalKp = 2;

        await service.PublishObservationsRecordedAsync();

        await service.WaitForAssessmentsAsync(1);
        var current = await service.GetAsync<AssessmentResponse>("assessments/current");
        Assert.Null(current.CurrentLevel);
        Assert.Empty(current.Findings);
    }

    [Fact]
    public async Task Event_waits_as_a_dead_letter_while_observation_fails_and_replay_processes_it()
    {
        await using var service = await Service.StartAsync(infrastructure);
        service.Observation.Kp = 6.67;
        service.Observation.Fails = true;
        await service.PublishObservationsRecordedAsync();
        await BecomesTrueAsync(
            async () => await service.MessageCountAsync(Service.DeadLetterQueue) == 1, "the event is a dead letter");
        Assert.Equal(0, await service.AssessmentCountAsync());

        service.Observation.Fails = false;
        using var replay = await service.PostAsAdminAsync("assessment/dead-letters/replay", null);

        Assert.Equal(1, (await replay.Content.ReadFromJsonAsync<ReplayResponse>(ContractJson.Options, Cancellation))!.MovedCount);
        Assert.Equal(Level.G3, Assert.Single(await service.WaitForWarningsAsync(1)).Data.Level);
    }

    [Theory]
    [InlineData("Admin:Key", "", "Admin:Key")]
    [InlineData("Observation:BaseUrl", "", "Observation:BaseUrl")]
    [InlineData("SolarWindRule:MinSamples", "16", "SolarWindRule")] // More than the minutes in the window.
    public async Task Wrong_setting_stops_the_startup(string setting, string value, string inMessage)
    {
        await using var service = new Service(infrastructure);
        await using var changed = service.WithWebHostBuilder(builder => builder.UseSetting(setting, value));

        var error = Assert.Throws<OptionsValidationException>(() => changed.CreateClient());

        Assert.Contains(inMessage, error.Message);
    }

    private sealed class Service(Infrastructure infrastructure) : WebApplicationFactory<AssessmentsController>
    {
        public const string DeadLetterQueue = "assessment.dead-letter";

        private const string AdminKey = "test-only-key";

        private readonly string _database = $"test_{Guid.NewGuid():N}";
        private readonly string _warningQueue = $"warnings_{Guid.NewGuid():N}";
        private readonly List<EventEnvelope<WarningIssued>> _received = [];

        public FakeObservation Observation { get; } = new();

        /// <summary>Starts the service and waits until its queue exists.</summary>
        public static async Task<Service> StartAsync(Infrastructure infrastructure)
        {
            var service = new Service(infrastructure);
            await infrastructure.UseChannelAsync(async channel =>
            {
                await channel.ExchangeDeclareAsync(EventRouting.Exchange, ExchangeType.Topic, durable: true);
                await channel.QueueDeclareAsync(service._warningQueue, durable: true, exclusive: false, autoDelete: false);
                await channel.QueueBindAsync(service._warningQueue, EventRouting.Exchange, EventRouting.KeyFor<WarningIssued>());
            });
            service.CreateClient().Dispose();
            await BecomesTrueAsync(service.IsReadingAsync, "the service reads its queue");
            return service;
        }

        public Task<HttpResponseMessage> StartDrillAsync(double kp) =>
            PostAsAdminAsync("drills", JsonContent.Create(new { kp }));

        public async Task<HttpResponseMessage> PostAsAdminAsync(string path, HttpContent? content)
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Add("X-Admin-Key", AdminKey);
            return await client.PostAsync("/api/admin/" + path, content, Cancellation);
        }

        public async Task<TResponse> GetAsync<TResponse>(string path) =>
            (await CreateClient().GetFromJsonAsync<TResponse>("/api/" + path, ContractJson.Options, Cancellation))!;

        public Task PublishObservationsRecordedAsync()
        {
            var message = EventEnvelope.Create(new ObservationsRecorded([Dataset.KpForecast]), Now);
            return infrastructure.UseChannelAsync(async channel => await channel.BasicPublishAsync(
                EventRouting.Exchange, EventRouting.KeyFor<ObservationsRecorded>(), mandatory: true,
                new BasicProperties { Persistent = true },
                JsonSerializer.SerializeToUtf8Bytes(message, ContractJson.Options), Cancellation));
        }

        /// <summary>
        /// Returns all WarningIssued events so far, in order. It waits for the expected number and then a
        /// little longer, so an event too many is also found.
        /// </summary>
        public async Task<IReadOnlyList<EventEnvelope<WarningIssued>>> WaitForWarningsAsync(int count)
        {
            await BecomesTrueAsync(
                async () =>
                {
                    await ReceiveAsync();
                    return _received.Count >= count;
                },
                $"{count} warnings are published");
            await Task.Delay(TimeSpan.FromSeconds(1), Cancellation); // Ten times the interval of the outbox.
            await ReceiveAsync();
            Assert.Equal(count, _received.Count);
            return _received;
        }

        public Task WaitForAssessmentsAsync(int count) =>
            BecomesTrueAsync(async () => await AssessmentCountAsync() == count, $"{count} assessments are saved");

        public async Task<long> AssessmentCountAsync()
        {
            await using var source = Npgsql.NpgsqlDataSource.Create(infrastructure.ConnectionStringFor(_database));
            await using var command = source.CreateCommand("SELECT count(*) FROM assessments");
            return (long)(await command.ExecuteScalarAsync(Cancellation))!;
        }

        public async Task<uint> MessageCountAsync(string queue)
        {
            uint count = 0;
            await infrastructure.UseChannelAsync(async channel => count = await channel.MessageCountAsync(queue));
            return count;
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();

            // The next test starts with empty queues. Deleting a queue that does not exist is not an error.
            await infrastructure.UseChannelAsync(async channel =>
            {
                foreach (var queue in new[] { "assessment", "assessment.retry", DeadLetterQueue, _warningQueue })
                {
                    await channel.QueueDeleteAsync(queue);
                }
            });
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:Assessment", infrastructure.ConnectionStringFor(_database));
            builder.UseSetting("Observation:BaseUrl", "http://observation");
            builder.UseSetting("Admin:Key", AdminKey);
            builder.UseSetting("RabbitMq:Host", "127.0.0.1");
            builder.UseSetting("RabbitMq:Port", infrastructure.RabbitMqPort.ToString());
            builder.UseSetting("RabbitMq:User", Infrastructure.RabbitMqUser);
            builder.UseSetting("RabbitMq:Password", Infrastructure.RabbitMqPassword);
            builder.UseSetting("RabbitMq:MaxAttempts", "2");
            builder.UseSetting("RabbitMq:RetryDelay", "00:00:00.200");
            builder.UseSetting("RabbitMq:OutboxInterval", "00:00:00.100");
            builder.UseSetting("Logging:LogLevel:Default", "None");
            builder.ConfigureTestServices(services =>
            {
                services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => Observation));
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FixedClock()));
            });
        }

        private Task ReceiveAsync() => infrastructure.UseChannelAsync(async channel =>
        {
            while (await channel.BasicGetAsync(_warningQueue, autoAck: true) is { } message)
            {
                _received.Add(JsonSerializer.Deserialize<EventEnvelope<WarningIssued>>(message.Body.Span, ContractJson.Options)!);
            }
        });

        private async Task<bool> IsReadingAsync()
        {
            try
            {
                uint consumers = 0;
                await infrastructure.UseChannelAsync(async channel => consumers = await channel.ConsumerCountAsync("assessment"));
                return consumers == 1;
            }
            catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
            {
                return false; // The queue does not exist yet.
            }
        }
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Answers like the Observation service, with one Kp value for the current period.</summary>
    private sealed class FakeObservation : HttpMessageHandler
    {
        private static readonly DateTimeOffset CurrentPeriod = Now.AddHours(-1);

        public double Kp { get; set; }

        public double? FinalKp { get; set; }

        public bool Fails { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Fails)
            {
                // Not 500: the HTTP client would try that again by itself, for several seconds.
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            var json = request.RequestUri!.AbsolutePath switch
            {
                "/api/observations/kp-index" => List(
                    FinalKp is { } final ? new[] { new KpReadingResponse(CurrentPeriod, final) } : []),
                "/api/observations/kp-forecast" => List(
                    new[] { new KpForecastEntryResponse(CurrentPeriod, Kp, KpForecastStatus.Estimated) }),
                "/api/observations/solar-wind" => List(Array.Empty<SolarWindSampleResponse>()),
                "/api/observations/noaa-alerts" => List(Array.Empty<NoaaAlertResponse>()),
                var path => throw new InvalidOperationException($"Unexpected call: {path}"),
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
        }

        private static string List<TItem>(TItem[] items) =>
            JsonSerializer.Serialize(new ListResponse<TItem>(items), ContractJson.Options);
    }
}
