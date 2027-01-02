using System.Globalization;
using System.Text.Json;

namespace Observation.Core.Parsing;

/// <summary>What all NOAA files have in common: a JSON list, and times without a zone that are in UTC.</summary>
internal static class NoaaJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        // If NOAA renames or removes a field, fail instead of storing zeros.
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    public static List<TRecord> ReadList<TRecord>(ReadOnlySpan<byte> json)
    {
        try
        {
            var records = JsonSerializer.Deserialize<List<TRecord?>>(json, Options)
                ?? throw new NoaaFormatException("Expected a list, but the file contains null.");
            return records
                .Select(record => record ?? throw new NoaaFormatException("The list contains null."))
                .ToList();
        }
        catch (JsonException exception)
        {
            throw new NoaaFormatException($"Unexpected JSON: {exception.Message}", exception);
        }
    }

    public static DateTimeOffset ReadUtcTime(string text, string format) =>
        DateTimeOffset.TryParseExact(
            text, format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
            ? time
            : throw new NoaaFormatException($"Unexpected time: '{text}'.");
}
