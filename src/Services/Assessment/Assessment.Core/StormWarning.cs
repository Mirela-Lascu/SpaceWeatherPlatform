namespace Assessment.Core;

/// <summary>A warning that was issued. Subscribers receive it until ValidUntil.</summary>
public sealed record StormWarning(
    Guid Id,
    WarningKind Kind,
    StormLevel Level,
    string Reason,
    DateTimeOffset IssuedAt,
    DateTimeOffset ValidUntil,
    bool IsDrill);
