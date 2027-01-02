namespace Observation.Core;

/// <summary>
/// A message issued by NOAA. ValidUntil is null when the text gives no end: alerts, watches and
/// cancelled warnings.
/// </summary>
public sealed record NoaaAlert(string ProductId, DateTimeOffset IssuedAt, DateTimeOffset? ValidUntil, string Message);
