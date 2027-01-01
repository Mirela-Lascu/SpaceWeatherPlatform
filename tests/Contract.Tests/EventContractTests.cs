using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceWeather.Contracts;
using SpaceWeather.Contracts.Events;

namespace Contract.Tests;

/// <summary>Checks that the C# events and the schemas in contracts/events/ describe the same messages.</summary>
public class EventContractTests
{
    private static readonly DateTimeOffset Time = new(2027, 1, 2, 20, 0, 0, TimeSpan.FromHours(2));

    private static readonly WarningIssued Warning =
        new(Guid.NewGuid(), WarningKind.Alert, StormLevel.G2, "Observed Kp 5.67", Time, IsDrill: false);

    public static TheoryData<string> RoutingKeys => [.. EventSchema.RoutingKeys];

    [Fact]
    public void Every_schema_has_a_csharp_event_and_the_reverse()
    {
        var events = typeof(IEvent).Assembly.GetTypes()
            .Where(type => type.IsClass && type.IsAssignableTo(typeof(IEvent)))
            .Select(RoutingKeyOf);

        Assert.Equal(EventSchema.RoutingKeys.Order(), events.Order());
    }

    [Theory]
    [MemberData(nameof(RoutingKeys))]
    public void Example_shows_every_field_and_is_valid(string routingKey)
    {
        var schema = EventSchema.Load(routingKey);

        var fields = schema.Json["properties"]!["data"]!["properties"]!.AsObject().Select(field => field.Key);

        Assert.True(schema.Accepts(schema.Example));
        Assert.Equal(fields.Order(), schema.Example["data"]!.AsObject().Select(field => field.Key).Order());
    }

    // Together with the test above, this fails if a field exists, or is named differently, on one side only.
    [Theory]
    [MemberData(nameof(RoutingKeys))]
    public void Csharp_reads_the_example_and_writes_the_same_message(string routingKey)
    {
        var example = EventSchema.Load(routingKey).Example;
        var eventType = typeof(IEvent).Assembly.GetTypes()
            .Single(type => type.IsClass && type.IsAssignableTo(typeof(IEvent)) && RoutingKeyOf(type) == routingKey);
        var envelopeType = typeof(EventEnvelope<>).MakeGenericType(eventType);

        var message = example.Deserialize(envelopeType, ContractJson.Options);
        var written = JsonSerializer.SerializeToNode(message, envelopeType, ContractJson.Options);

        Assert.True(JsonNode.DeepEquals(example, written), $"Written: {written}");
    }

    [Fact]
    public void New_events_match_their_schemas()
    {
        AssertMatchesSchema(new ObservationsRecorded([Dataset.SolarWind, Dataset.NoaaAlerts]));
        AssertMatchesSchema(Warning);
        AssertMatchesSchema(new SubscriptionRequested(Guid.NewGuid(), "person@example.com", "code", Time));
    }

    [Theory]
    [InlineData(typeof(Dataset), "observations.recorded.v1", "$.properties.data.properties.datasets.items.enum")]
    [InlineData(typeof(WarningKind), "warning.issued.v1", "$.properties.data.properties.kind.enum")]
    [InlineData(typeof(StormLevel), "warning.issued.v1", "$.properties.data.properties.level.enum")]
    public void Csharp_enum_has_the_same_values_as_the_schema(Type enumType, string routingKey, string path)
    {
        var inSchema = path.Split('.').Skip(1)
            .Aggregate(EventSchema.Load(routingKey).Json, (node, name) => node[name]!)
            .AsArray().Select(value => value!.GetValue<string>());

        var inCsharp = Enum.GetValues(enumType).Cast<object>()
            .Select(value => JsonSerializer.SerializeToNode(value, enumType, ContractJson.Options)!.GetValue<string>());

        Assert.Equal(inSchema, inCsharp);
    }

    // Shows that the schemas really reject wrong messages, so the tests above mean something.
    [Theory]
    [InlineData("level", "G6")]
    [InlineData("validUntil", "2027-01-02T18:00:00")]
    [InlineData("validUntil", "2027-01-02T18:00:00+00:00")]
    [InlineData("warningId", "not-a-uuid")]
    [InlineData("reason", null)]
    public void Schema_and_csharp_reject_a_wrong_value(string field, string? value)
    {
        var schema = EventSchema.Load("warning.issued.v1");
        var message = schema.Example.DeepClone();
        message["data"]![field] = value;

        Assert.False(schema.Accepts(message));
        Assert.Throws<JsonException>(() => Read<WarningIssued>(message));
    }

    [Fact]
    public void Schema_and_csharp_reject_a_missing_field()
    {
        var schema = EventSchema.Load("warning.issued.v1");
        var message = schema.Example.DeepClone();
        message["data"]!.AsObject().Remove("isDrill");

        Assert.False(schema.Accepts(message));
        Assert.Throws<JsonException>(() => Read<WarningIssued>(message));
    }

    [Fact]
    public void A_new_optional_field_does_not_break_consumers()
    {
        var schema = EventSchema.Load("warning.issued.v1");
        var message = schema.Example.DeepClone();
        message["data"]!["addedLater"] = "something";

        Assert.True(schema.Accepts(message));
        Assert.Equal(StormLevel.G2, Read<WarningIssued>(message).Data.Level);
    }

    [Fact]
    public void Times_are_written_in_utc()
    {
        var json = JsonSerializer.SerializeToNode(Warning, ContractJson.Options)!;

        Assert.Equal("2027-01-02T18:00:00Z", json["validUntil"]!.GetValue<string>());
    }

    [Fact]
    public void Personal_data_is_not_in_the_log_text()
    {
        var text = new SubscriptionRequested(Guid.NewGuid(), "person@example.com", "secret-code", Time).ToString();

        Assert.DoesNotContain("person@example.com", text);
        Assert.DoesNotContain("secret-code", text);
    }

    private static void AssertMatchesSchema<TEvent>(TEvent data) where TEvent : IEvent
    {
        var message = JsonSerializer.SerializeToNode(EventEnvelope.Create(data, Time), ContractJson.Options);

        Assert.True(EventSchema.Load(EventRouting.KeyFor<TEvent>()).Accepts(message), $"Written: {message}");
    }

    private static EventEnvelope<TEvent> Read<TEvent>(JsonNode message) =>
        message.Deserialize<EventEnvelope<TEvent>>(ContractJson.Options)!;

    private static string RoutingKeyOf(Type eventType) =>
        (string)typeof(EventRouting).GetMethod(nameof(EventRouting.KeyFor))!.MakeGenericMethod(eventType).Invoke(null, null)!;
}
