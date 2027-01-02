using System.Text.Json.Serialization;

namespace Observation.Core.Parsing;

/// <summary>
/// Reads rtsw_mag_1m.json (magnetic field) and rtsw_wind_1m.json (speed and density) and joins them.
/// Only records of the active spacecraft are used.
/// </summary>
public static class SolarWindParser
{
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss";

    /// <summary>
    /// Returns the minutes for which both files have a measurement. The wind file can be a minute behind;
    /// that minute is then complete in a later download.
    /// </summary>
    public static IReadOnlyList<SolarWindSample> Parse(ReadOnlySpan<byte> magneticJson, ReadOnlySpan<byte> windJson)
    {
        var magnetic = NoaaJson.ReadList<MagneticRecord>(magneticJson)
            .Where(record => record is { Active: true, Bz: not null, Bt: >= 0 })
            .DistinctBy(record => ReadMinute(record.TimeTag));

        var wind = NoaaJson.ReadList<WindRecord>(windJson)
            .Where(record => record is { Active: true, Speed: > 0 })
            .DistinctBy(record => ReadMinute(record.TimeTag));

        return magnetic
            .Join(
                wind,
                record => ReadMinute(record.TimeTag),
                record => ReadMinute(record.TimeTag),
                (field, flow) => new SolarWindSample(
                    ReadMinute(field.TimeTag),
                    field.Bz!.Value,
                    field.Bt!.Value,
                    flow.Speed!.Value,
                    flow.Density is >= 0 ? flow.Density : null))
            .OrderBy(sample => sample.Time)
            .ToList();
    }

    // One spacecraft (IMAP) stamps its wind data 10 seconds into the minute, so the seconds are removed.
    private static DateTimeOffset ReadMinute(string text)
    {
        var time = NoaaJson.ReadUtcTime(text, TimeFormat);
        return time.AddSeconds(-time.Second);
    }

    private sealed record MagneticRecord(
        [property: JsonPropertyName("time_tag")] string TimeTag,
        [property: JsonPropertyName("active")] bool Active,
        [property: JsonPropertyName("bz_gsm")] double? Bz,
        [property: JsonPropertyName("bt")] double? Bt);

    private sealed record WindRecord(
        [property: JsonPropertyName("time_tag")] string TimeTag,
        [property: JsonPropertyName("active")] bool Active,
        [property: JsonPropertyName("proton_speed")] double? Speed,
        [property: JsonPropertyName("proton_density")] double? Density);
}
