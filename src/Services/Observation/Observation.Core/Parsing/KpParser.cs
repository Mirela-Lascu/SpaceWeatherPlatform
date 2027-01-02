using System.Text.Json.Serialization;

namespace Observation.Core.Parsing;

/// <summary>Reads noaa-planetary-k-index.json and noaa-planetary-k-index-forecast.json.</summary>
public static class KpParser
{
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss";

    public static IReadOnlyList<KpReading> ParseReadings(ReadOnlySpan<byte> json) =>
        NoaaJson.ReadList<ReadingRecord>(json)
            .Where(record => IsValid(record.Kp))
            .Select(record => new KpReading(NoaaJson.ReadUtcTime(record.TimeTag, TimeFormat), record.Kp!.Value))
            .ToList();

    public static IReadOnlyList<KpForecastEntry> ParseForecast(ReadOnlySpan<byte> json) =>
        NoaaJson.ReadList<ForecastRecord>(json)
            .Where(record => IsValid(record.Kp))
            .Select(record => new KpForecastEntry(
                NoaaJson.ReadUtcTime(record.TimeTag, TimeFormat), record.Kp!.Value, ReadStatus(record.Observed)))
            .ToList();

    // Skips a missing value: null, or a number outside the scale.
    private static bool IsValid(double? kp) => kp is >= 0 and <= 9;

    private static KpStatus ReadStatus(string text) => text switch
    {
        "observed" => KpStatus.Observed,
        "estimated" => KpStatus.Estimated,
        "predicted" => KpStatus.Predicted,
        _ => throw new NoaaFormatException($"Unexpected Kp status: '{text}'."),
    };

    // The two files write the name differently: "Kp" and "kp".
    private sealed record ReadingRecord(
        [property: JsonPropertyName("time_tag")] string TimeTag,
        [property: JsonPropertyName("Kp")] double? Kp);

    private sealed record ForecastRecord(
        [property: JsonPropertyName("time_tag")] string TimeTag,
        [property: JsonPropertyName("kp")] double? Kp,
        [property: JsonPropertyName("observed")] string Observed);
}
