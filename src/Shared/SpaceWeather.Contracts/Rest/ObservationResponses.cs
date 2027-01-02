namespace SpaceWeather.Contracts.Rest;

// The responses in contracts/openapi/observation.yaml.

/// <summary>A list is wrapped in an object, so that fields can be added next to it later.</summary>
public sealed record ListResponse<TItem>(IReadOnlyList<TItem> Items);

public sealed record KpReadingResponse(DateTimeOffset Time, double Kp);

public sealed record KpForecastEntryResponse(DateTimeOffset Time, double Kp, KpForecastStatus Status);

public enum KpForecastStatus
{
    Observed,
    Estimated,
    Predicted,
}

public sealed record SolarWindSampleResponse(DateTimeOffset Time, double Bz, double Bt, double Speed, double? Density);

public sealed record NoaaAlertResponse(
    string ProductId, DateTimeOffset IssuedAt, DateTimeOffset? ValidUntil, string Message);
