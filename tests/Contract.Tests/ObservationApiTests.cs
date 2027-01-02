using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Observation.Api.Controllers;
using Observation.Core;

namespace Contract.Tests;

/// <summary>Checks the running Observation service against contracts/openapi/observation.yaml. It needs no database.</summary>
public sealed class ObservationApiTests(ObservationApiTests.Service service) : IClassFixture<ObservationApiTests.Service>
{
    private const string Root = "/api/observations/";

    private static readonly OpenApiDocument Document = OpenApiDocument.Load("observation");

    public static TheoryData<string> Paths => [.. Document.Operations.Select(operation => operation.Split(' ')[1])];

    public static TheoryData<string> PathsWithHours => [Root + "kp-index", Root + "solar-wind", Root + "noaa-alerts"];

    [Fact]
    public void Service_offers_exactly_the_documented_operations()
    {
        var offered = service.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .Cast<ControllerActionDescriptor>()
            .SelectMany(action => action.ActionConstraints!
                .OfType<Microsoft.AspNetCore.Mvc.ActionConstraints.HttpMethodActionConstraint>()
                .SelectMany(constraint => constraint.HttpMethods)
                .Select(method => $"{method} /{action.AttributeRouteInfo!.Template}"));

        Assert.Equal(Document.Operations.Order(), offered.Order());
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Response_matches_the_document(string path)
    {
        var body = await GetJsonAsync(path, HttpStatusCode.OK, "application/json");

        Assert.True(Document.Accepts(Document.ResponseSchema(path, "get", 200), body), $"Response: {body}");

        // Every list has two items, and together they show that each documented field is sent, and no other.
        var items = body["items"]!.AsArray();
        Assert.Equal(2, items.Count);
        Assert.All(items, item => Assert.Equal(
            Document.ItemFields(path).Keys.Order(), item!.AsObject().Select(field => field.Key).Order()));
    }

    [Fact]
    public async Task Values_arrive_unchanged()
    {
        var wind = await GetJsonAsync(Root + "solar-wind", HttpStatusCode.OK, "application/json");

        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{"time":"2026-12-30T18:49:00Z","bz":-12.5,"bt":14.1,"speed":626.5,"density":null}"""),
            wind["items"]![0]));
    }

    [Theory]
    [MemberData(nameof(PathsWithHours))]
    public async Task Hours_follow_the_documented_limits(string path)
    {
        var hours = Document.Parameter("hours");
        var (minimum, maximum) = (hours["minimum"]!.ToString(), hours["maximum"]!.ToString());

        await GetJsonAsync($"{path}?hours={minimum}", HttpStatusCode.OK, "application/json");
        await GetJsonAsync($"{path}?hours={maximum}", HttpStatusCode.OK, "application/json");
        foreach (var wrong in new[] { "0", maximum + "0", "abc" })
        {
            var problem = await GetJsonAsync($"{path}?hours={wrong}", HttpStatusCode.BadRequest, "application/problem+json");
            Assert.True(Document.Accepts(Document.ResponseSchema(path, "get", 400), problem));
        }
    }

    [Fact]
    public async Task Hours_have_the_documented_default()
    {
        await GetJsonAsync(Root + "kp-index", HttpStatusCode.OK, "application/json");

        var expected = Service.Now.AddHours(-int.Parse(Document.Parameter("hours")["default"]!.ToString()));
        Assert.Equal(expected, service.Repository.LastSince);
    }

    // Shows that the document really rejects wrong responses, so the tests above mean something.
    [Theory]
    [InlineData("time", "2026-12-30T18:49:00")]
    [InlineData("status", "guessed")]
    [InlineData("kp", "4.67")]
    public async Task Document_rejects_a_wrong_value(string field, string value)
    {
        const string path = Root + "kp-forecast";
        var body = await GetJsonAsync(path, HttpStatusCode.OK, "application/json");
        body["items"]![0]![field] = value;

        Assert.False(Document.Accepts(Document.ResponseSchema(path, "get", 200), body));
    }

    private async Task<JsonNode> GetJsonAsync(string address, HttpStatusCode status, string contentType)
    {
        using var response = await service.CreateClient().GetAsync(address, TestContext.Current.CancellationToken);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
        return JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
    }

    /// <summary>The real service with a fake repository, and without the workers that need a database or NOAA.</summary>
    public sealed class Service : WebApplicationFactory<ObservationsController>
    {
        public static readonly DateTimeOffset Now = new(2026, 12, 30, 18, 52, 0, TimeSpan.Zero);

        internal FakeRepository Repository { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("RabbitMq:Host", "not-used");
            builder.UseSetting("RabbitMq:User", "not-used");
            builder.UseSetting("RabbitMq:Password", "not-used");
            builder.ConfigureTestServices(services =>
            {
                var workers = services.Where(service =>
                    service.ServiceType == typeof(IHostedService)
                    && service.ImplementationType?.Assembly.GetName().Name is "Observation.Api" or "SpaceWeather.Messaging");
                foreach (var worker in workers.ToList())
                {
                    services.Remove(worker);
                }

                services.Replace(ServiceDescriptor.Singleton<IObservationRepository>(Repository));
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FixedClock()));
            });
        }

        private sealed class FixedClock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => Now;
        }
    }

    internal sealed class FakeRepository : IObservationRepository
    {
        private static readonly DateTimeOffset Time = new(2026, 12, 30, 18, 49, 0, TimeSpan.Zero);

        public DateTimeOffset LastSince { get; private set; }

        public Task<IReadOnlyList<KpReading>> GetKpReadingsAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
            Return(since, new KpReading(Time, 4.67), new KpReading(Time.AddHours(3), 9));

        public Task<IReadOnlyList<KpForecastEntry>> GetKpForecastAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
            Return(
                since,
                new KpForecastEntry(Time, 5.33, KpStatus.Estimated),
                new KpForecastEntry(Time.AddHours(3), 0, KpStatus.Predicted));

        public Task<IReadOnlyList<SolarWindSample>> GetSolarWindAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
            Return(
                since,
                new SolarWindSample(Time, -12.5, 14.1, 626.5, null),
                new SolarWindSample(Time.AddMinutes(1), 0.2, 6.09, 626.5, 2.09));

        public Task<IReadOnlyList<NoaaAlert>> GetNoaaAlertsAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
            Return(
                since,
                new NoaaAlert("K05W", Time.AddMilliseconds(327), Time.AddHours(5), "WARNING"),
                new NoaaAlert("A20F", Time.AddHours(1), null, "WATCH"));

        public Task<int> SaveKpReadingsAsync(IReadOnlyList<KpReading> readings, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> SaveKpForecastAsync(IReadOnlyList<KpForecastEntry> forecast, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> SaveSolarWindAsync(IReadOnlyList<SolarWindSample> samples, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> SaveNoaaAlertsAsync(IReadOnlyList<NoaaAlert> alerts, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        private Task<IReadOnlyList<TRecord>> Return<TRecord>(DateTimeOffset since, params TRecord[] records)
        {
            LastSince = since;
            return Task.FromResult<IReadOnlyList<TRecord>>(records);
        }
    }
}
