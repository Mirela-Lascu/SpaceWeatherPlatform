namespace Assessment.Core;

/// <summary>The measurements that the storm rules need. They come from the Observation service.</summary>
public sealed record SpaceWeatherData(
    IReadOnlyList<KpValue> Kp,
    IReadOnlyList<SolarWindSample> SolarWind,
    IReadOnlyList<NoaaAlert> NoaaAlerts);

/// <summary>
/// The Kp of one 3-hour period. The period can be in the future, even for an estimated value.
/// </summary>
public sealed record KpValue(DateTimeOffset Start, double Kp, KpStatus Status)
{
    public static readonly TimeSpan PeriodLength = TimeSpan.FromHours(3);

    public DateTimeOffset End => Start + PeriodLength;
}

public enum KpStatus
{
    Observed,
    Estimated,
    Predicted,
}

/// <summary>The solar wind in one minute: Bz in nT and speed in km/s.</summary>
public sealed record SolarWindSample(DateTimeOffset Time, double Bz, double Speed);

/// <summary>A message from NOAA. ValidUntil is null for alerts, watches and cancelled warnings.</summary>
public sealed record NoaaAlert(string ProductId, DateTimeOffset? ValidUntil);
