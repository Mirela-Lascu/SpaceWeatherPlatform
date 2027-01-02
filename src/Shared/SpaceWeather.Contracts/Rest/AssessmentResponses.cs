using SpaceWeather.Contracts.Events;

namespace SpaceWeather.Contracts.Rest;

// The responses in contracts/openapi/assessment.yaml.

/// <summary>CurrentLevel is null when no storm is happening.</summary>
public sealed record AssessmentResponse(
    DateTimeOffset AssessedAt, StormLevel? CurrentLevel, IReadOnlyList<FindingResponse> Findings);

public sealed record FindingResponse(WarningKind Kind, StormLevel Level, string Reason, DateTimeOffset ValidUntil);

public sealed record WarningResponse(
    Guid WarningId,
    WarningKind Kind,
    StormLevel Level,
    string Reason,
    DateTimeOffset IssuedAt,
    DateTimeOffset ValidUntil,
    bool IsDrill);

public sealed record ReplayResponse(int MovedCount);
