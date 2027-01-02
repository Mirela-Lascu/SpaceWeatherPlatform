namespace Assessment.Core;

/// <summary>What one rule found. ValidUntil is calculated from the time of the data, not of the check.</summary>
public sealed record StormFinding(WarningKind Kind, StormLevel Level, string Reason, DateTimeOffset ValidUntil);

/// <summary>The order is from the least to the most urgent.</summary>
public enum WarningKind
{
    /// <summary>A storm is likely in the next 24 hours.</summary>
    Watch,

    /// <summary>A storm is expected soon.</summary>
    Warning,

    /// <summary>A storm is happening.</summary>
    Alert,
}
