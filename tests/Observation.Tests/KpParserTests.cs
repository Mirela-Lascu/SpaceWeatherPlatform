using System.Text;
using Observation.Core;
using Observation.Core.Parsing;
using static Observation.Tests.Fixture;

namespace Observation.Tests;

public class KpParserTests
{
    [Fact]
    public void Reads_the_final_values()
    {
        var readings = KpParser.ParseReadings(Read("noaa-planetary-k-index.json"));

        Assert.Equal(5, readings.Count);
        Assert.Equal(new KpReading(Utc("2026-12-23T15:00:00"), 4.67), readings[0]);
        Assert.Equal(new KpReading(Utc("2026-12-24T03:00:00"), 5.67), readings[^1]);
    }

    [Fact]
    public void Reads_the_forecast_with_its_three_kinds_of_value()
    {
        var forecast = KpParser.ParseForecast(Read("noaa-planetary-k-index-forecast.json"));

        Assert.Equal(
            [
                new(Utc("2026-12-30T12:00:00"), 3.0, KpStatus.Observed),
                new(Utc("2026-12-30T15:00:00"), 3.67, KpStatus.Observed),
                new(Utc("2026-12-30T18:00:00"), 3.0, KpStatus.Estimated),
                new(Utc("2026-12-30T21:00:00"), 5.33, KpStatus.Estimated),
                new(Utc("2026-12-31T00:00:00"), 2.33, KpStatus.Predicted),
                new(Utc("2026-12-31T03:00:00"), 3.33, KpStatus.Predicted),
            ],
            forecast);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("-1")]
    [InlineData("9.33")]
    public void Skips_a_value_that_was_not_measured(string kp)
    {
        var json = $$"""[{"time_tag":"2026-12-23T00:00:00","Kp":{{kp}}},{"time_tag":"2026-12-23T03:00:00","Kp":9}]""";

        var reading = Assert.Single(KpParser.ParseReadings(Encoding.UTF8.GetBytes(json)));

        Assert.Equal(9, reading.Kp);
    }

    [Theory]
    [InlineData("<html>Service unavailable</html>")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("""{"error":"not found"}""")]
    [InlineData("""[{"time_tag":"2026-12-23T00:00:00","k_index":5}]""")]
    [InlineData("""[{"time_tag":null,"Kp":5}]""")]
    [InlineData("""[{"time_tag":"23 Dec 2026","Kp":5}]""")]
    public void Refuses_a_file_with_another_structure(string json) =>
        Assert.Throws<NoaaFormatException>(() => KpParser.ParseReadings(Encoding.UTF8.GetBytes(json)));

    [Fact]
    public void Refuses_an_unknown_status() =>
        Assert.Throws<NoaaFormatException>(() => KpParser.ParseForecast(
            """[{"time_tag":"2026-12-23T00:00:00","kp":5,"observed":"guessed"}]"""u8));
}
