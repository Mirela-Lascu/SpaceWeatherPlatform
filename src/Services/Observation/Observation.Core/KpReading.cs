namespace Observation.Core;

/// <summary>A final Kp value. Time is the start of its 3-hour period.</summary>
public sealed record KpReading(DateTimeOffset Time, double Kp);
