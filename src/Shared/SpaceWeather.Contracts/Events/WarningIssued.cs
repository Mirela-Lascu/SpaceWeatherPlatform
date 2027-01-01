using System.Text.Json.Serialization;

namespace SpaceWeather.Contracts.Events;

/// <summary>Assessment decided that subscribers must be warned.</summary>
public sealed record WarningIssued(
    Guid WarningId,
    WarningKind Kind,
    StormLevel Level,
    string Reason,
    DateTimeOffset ValidUntil,
    bool IsDrill) : IEvent
{
    public static string Type => "warning.issued";

    public static int Version => 1;
}

public enum WarningKind
{
    /// <summary>A storm is happening.</summary>
    Alert,

    /// <summary>A storm is expected soon.</summary>
    Warning,

    /// <summary>A storm is likely in the next 24 hours.</summary>
    Watch,
}

/// <summary>NOAA geomagnetic storm scale.</summary>
public enum StormLevel
{
    // The attribute keeps the capital G; the camelCase rule would write "g1".
    [JsonStringEnumMemberName("G1")] G1 = 1,
    [JsonStringEnumMemberName("G2")] G2 = 2,
    [JsonStringEnumMemberName("G3")] G3 = 3,
    [JsonStringEnumMemberName("G4")] G4 = 4,
    [JsonStringEnumMemberName("G5")] G5 = 5,
}
