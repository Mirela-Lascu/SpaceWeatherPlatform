namespace Observation.Core;

/// <summary>
/// A Kp value from NOAA's forecast. Time is the start of its 3-hour period, which can be in the future
/// even for an estimated value.
/// </summary>
public sealed record KpForecastEntry(DateTimeOffset Time, double Kp, KpStatus Status);

/// <summary>How NOAA obtained a Kp value.</summary>
public enum KpStatus
{
    Observed,
    Estimated,
    Predicted,
}
