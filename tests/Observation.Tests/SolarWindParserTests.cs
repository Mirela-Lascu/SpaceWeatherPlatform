using System.Text;
using Observation.Core;
using Observation.Core.Parsing;
using static Observation.Tests.Fixture;

namespace Observation.Tests;

public class SolarWindParserTests
{
    // In the fixtures the active spacecraft has no wind at 07:18 (a gap) and none yet at 18:51.
    [Fact]
    public void Joins_the_active_records_of_both_files_by_minute()
    {
        var samples = SolarWindParser.Parse(Read("rtsw_mag_1m.json"), Read("rtsw_wind_1m.json"));

        Assert.Equal(
            [
                new(Utc("2026-12-30T07:17:00"), 0.05, 9.97, 580.8, 3.27),
                new(Utc("2026-12-30T07:19:00"), 2.58, 10.08, 569.6, 3.29),
                new(Utc("2026-12-30T18:49:00"), 0.68, 6.04, 627.1, 2.21),
                new(Utc("2026-12-30T18:50:00"), 0.2, 6.09, 626.5, 2.09),
            ],
            samples);
    }

    [Fact]
    public void Joins_records_of_the_same_minute_with_different_seconds()
    {
        var sample = Assert.Single(Parse(Magnetic(), Wind(time: "2026-12-30T07:18:10")));

        Assert.Equal(Utc("2026-12-30T07:18:00"), sample.Time);
    }

    [Fact]
    public void Skips_a_minute_without_field_or_speed()
    {
        Assert.Empty(Parse(Magnetic(bz: "null"), Wind()));
        Assert.Empty(Parse(Magnetic(bt: "null"), Wind()));
        Assert.Empty(Parse(Magnetic(bt: "-9999.9"), Wind()));
        Assert.Empty(Parse(Magnetic(), Wind(speed: "null")));
        Assert.Empty(Parse(Magnetic(), Wind(speed: "-9999.9")));
    }

    [Fact]
    public void Keeps_a_minute_without_density()
    {
        Assert.Null(Assert.Single(Parse(Magnetic(), Wind(density: "null"))).Density);
        Assert.Null(Assert.Single(Parse(Magnetic(), Wind(density: "-9999.9"))).Density);
    }

    [Fact]
    public void Uses_one_record_when_a_minute_is_repeated() =>
        Assert.Single(Parse($"{Magnetic()},{Magnetic()}", $"{Wind()},{Wind()}"));

    private static IReadOnlyList<SolarWindSample> Parse(string magnetic, string wind) =>
        SolarWindParser.Parse(Encoding.UTF8.GetBytes($"[{magnetic}]"), Encoding.UTF8.GetBytes($"[{wind}]"));

    private static string Magnetic(string bz = "-12.5", string bt = "14") =>
        $$"""{"time_tag":"2026-12-30T07:18:00","active":true,"bz_gsm":{{bz}},"bt":{{bt}}}""";

    private static string Wind(string time = "2026-12-30T07:18:00", string speed = "600", string density = "3") =>
        $$"""{"time_tag":"{{time}}","active":true,"proton_speed":{{speed}},"proton_density":{{density}}}""";
}
