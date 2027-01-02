using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Assessment.Api.Controllers;
using Assessment.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceWeather.Contracts;
using SpaceWeather.Contracts.Rest;

namespace Contract.Tests;

/// <summary>Checks the running Assessment service against contracts/openapi/assessment.yaml. It needs no database.</summary>
public sealed class AssessmentApiTests : IAsyncDisposable
{
    private const string Current = "/api/assessments/current";
    private const string Warnings = "/api/warnings";
    private const string Drills = "/api/admin/drills";
    private const string Replay = "/api/admin/assessment/dead-letters/replay";

    private static readonly OpenApiDocument Document = OpenApiDocument.Load("assessment");

    private readonly Service _service = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _service.DisposeAsync();

    [Fact]
    public void Service_offers_exactly_the_documented_operations() =>
        Assert.Equal(Document.Operations.Order(), _service.Services.OfferedOperations().Order());

    [Fact]
    public async Task Current_assessment_matches_the_document()
    {
        _service.Repository.Newest = new StormAssessment(
            Guid.NewGuid(), Service.Now, [Finding(WarningKind.Alert, StormLevel.G1), Finding(WarningKind.Watch, StormLevel.G3)]);

        var body = await GetAsync(Current, 200);

        Assert.Equal("G1", body["currentLevel"]!.GetValue<string>());
        Assert.Equal(["alert", "watch"], body["findings"]!.AsArray().Select(finding => finding!["kind"]!.GetValue<string>()));
        AssertHasExactlyTheFieldsOf("Assessment", body);
        AssertHasExactlyTheFieldsOf("Finding", body["findings"]![0]!);
    }

    [Fact]
    public async Task Quiet_sun_has_a_null_level_and_no_findings()
    {
        _service.Repository.Newest = new StormAssessment(Guid.NewGuid(), Service.Now, []);

        var body = await GetAsync(Current, 200);

        Assert.True(body.AsObject().ContainsKey("currentLevel"));
        Assert.Null(body["currentLevel"]);
    }

    [Fact]
    public async Task Without_an_assessment_the_answer_is_404() => await GetAsync(Current, 404);

    [Fact]
    public async Task Warnings_match_the_document()
    {
        _service.Repository.Warnings.Add(new StormWarning(
            Guid.NewGuid(), WarningKind.Warning, StormLevel.G5, "Test", Service.Now, Service.Now.AddHours(1), IsDrill: false));

        var body = await GetAsync(Warnings, 200);

        AssertHasExactlyTheFieldsOf("Warning", Assert.Single(body["items"]!.AsArray())!);
        Assert.Equal(Service.Now.AddHours(-24), _service.Repository.LastSince); // The documented default.
    }

    [Theory]
    [InlineData("1", 200)]
    [InlineData("168", 200)]
    [InlineData("0", 400)]
    [InlineData("169", 400)]
    public async Task Hours_follow_the_documented_limits(string hours, int status) =>
        await GetAsync(Warnings, status, $"?hours={hours}");

    [Fact]
    public async Task Drill_returns_the_warning_and_a_repeat_is_refused()
    {
        var drill = await PostAsync(Drills, 201, """{"kp":7.33}""");

        AssertHasExactlyTheFieldsOf("Warning", drill);
        Assert.Equal("G3", drill["level"]!.GetValue<string>());
        Assert.True(drill["isDrill"]!.GetValue<bool>());
        Assert.Equal("2027-01-02T19:15:00Z", drill["validUntil"]!.GetValue<string>()); // The documented default.

        await PostAsync(Drills, 409, """{"kp":7.33}""");
    }

    [Theory]
    [InlineData("""{"kp":4.67,"validMinutes":1}""", 201)]
    [InlineData("""{"kp":9,"validMinutes":180}""", 201)]
    [InlineData("""{"kp":4.66}""", 400)] // Below storm level.
    [InlineData("""{"kp":9.01}""", 400)]
    [InlineData("""{"kp":5,"validMinutes":0}""", 400)]
    [InlineData("""{"kp":5,"validMinutes":181}""", 400)]
    [InlineData("""{"validMinutes":15}""", 400)]
    [InlineData("not JSON", 400)]
    public async Task Service_and_document_accept_the_same_drills(string request, int status)
    {
        if (request.StartsWith('{'))
        {
            var schema = JsonNode.Parse("""{"$ref":"#/components/schemas/DrillRequest"}""")!;
            Assert.Equal(status == 201, Document.Accepts(schema, JsonNode.Parse(request)));
        }

        await PostAsync(Drills, status, request);

        Assert.Equal(status == 201 ? 1 : 0, _service.Repository.Warnings.Count);
    }

    [Theory]
    [InlineData(Drills, null)]
    [InlineData(Drills, "")]
    [InlineData(Drills, "wrong")]
    [InlineData(Replay, null)]
    [InlineData(Replay, "wrong")]
    public async Task Admin_endpoints_need_the_right_key(string path, string? key)
    {
        await PostAsync(path, 401, """{"kp":9}""", key);

        Assert.Empty(_service.Repository.Warnings);
    }

    // The replay itself needs a broker and is tested in Integration.Tests.
    [Fact]
    public void Replay_result_matches_the_document()
    {
        var body = JsonSerializer.SerializeToNode(new ReplayResponse(3), ContractJson.Options);

        Assert.True(Document.Accepts(Document.ResponseSchema(Replay, "post", 200), body), $"Response: {body}");
    }

    private static StormFinding Finding(WarningKind kind, StormLevel level) =>
        new(kind, level, "Test", Service.Now.AddHours(2));

    private static void AssertHasExactlyTheFieldsOf(string schema, JsonNode body) => Assert.Equal(
        Document.Schema(schema)["properties"]!.AsObject().Select(field => field.Key).Order(),
        body.AsObject().Select(field => field.Key).Order());

    private async Task<JsonNode> GetAsync(string path, int status, string query = "")
    {
        using var response = await _service.CreateClient().GetAsync(path + query, Cancellation);
        return await CheckAsync(response, path, "get", status);
    }

    private async Task<JsonNode> PostAsync(string path, int status, string request, string? key = Service.AdminKey)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(request, Encoding.UTF8, "application/json"),
        };
        if (key is not null)
        {
            message.Headers.Add("X-Admin-Key", key);
        }

        using var response = await _service.CreateClient().SendAsync(message, Cancellation);
        return await CheckAsync(response, path, "post", status);
    }

    /// <summary>Every response in these tests must have a documented status, content type and schema.</summary>
    private static async Task<JsonNode> CheckAsync(HttpResponseMessage response, string path, string method, int status)
    {
        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        Assert.Equal(
            status < 400 ? "application/json" : "application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonNode>(Cancellation);
        Assert.True(Document.Accepts(Document.ResponseSchema(path, method, status), body), $"Response: {body}");
        return body!;
    }

    /// <summary>The real service with a repository in memory, and without the workers.</summary>
    private sealed class Service : WebApplicationFactory<AssessmentsController>
    {
        public const string AdminKey = "test-only-key";

        public static readonly DateTimeOffset Now = new(2027, 1, 2, 19, 0, 0, TimeSpan.Zero);

        public FakeRepository Repository { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseNoRabbitMq();
            builder.UseSetting("Admin:Key", AdminKey);
            builder.UseSetting("Observation:BaseUrl", "http://not-used");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveWorkersAndStopClock("Assessment.Api", Now);
                services.Replace(ServiceDescriptor.Singleton<IAssessmentRepository>(Repository));
            });
        }
    }

    private sealed class FakeRepository : IAssessmentRepository
    {
        public StormAssessment? Newest { get; set; }

        public List<StormWarning> Warnings { get; } = [];

        public DateTimeOffset LastSince { get; private set; }

        public Task SaveAssessmentAsync(StormAssessment assessment, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<StormWarning>> IssueWarningsAsync(
            Func<IReadOnlyList<StormWarning>, IReadOnlyList<StormWarning>> decide,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            var issued = decide([.. Warnings]);
            Warnings.AddRange(issued);
            return Task.FromResult(issued);
        }

        public Task<StormAssessment?> GetNewestAssessmentAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Newest);

        public Task<IReadOnlyList<StormWarning>> GetWarningsAsync(DateTimeOffset since, CancellationToken cancellationToken)
        {
            LastSince = since;
            return Task.FromResult<IReadOnlyList<StormWarning>>(Warnings);
        }
    }
}
