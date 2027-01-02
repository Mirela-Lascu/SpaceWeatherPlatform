using Assessment.Core;
using SpaceWeather.Contracts.Rest;
using Contract = SpaceWeather.Contracts.Events;

namespace Assessment.Api;

/// <summary>
/// Translates domain objects to the contract. The two have separate types, so one can change without the other.
/// </summary>
internal static class ContractMapping
{
    public static Contract.WarningIssued ToEvent(this StormWarning warning) => new(
        warning.Id, Convert(warning.Kind), Convert(warning.Level), warning.Reason, warning.ValidUntil, warning.IsDrill);

    public static WarningResponse ToResponse(this StormWarning warning) => new(
        warning.Id, Convert(warning.Kind), Convert(warning.Level), warning.Reason,
        warning.IssuedAt, warning.ValidUntil, warning.IsDrill);

    public static AssessmentResponse ToResponse(this StormAssessment assessment) => new(
        assessment.AssessedAt,
        assessment.CurrentLevel is { } level ? Convert(level) : null,
        [.. assessment.Findings.Select(finding => new FindingResponse(
            Convert(finding.Kind), Convert(finding.Level), finding.Reason, finding.ValidUntil))]);

    private static Contract.WarningKind Convert(WarningKind kind) => kind switch
    {
        WarningKind.Watch => Contract.WarningKind.Watch,
        WarningKind.Warning => Contract.WarningKind.Warning,
        WarningKind.Alert => Contract.WarningKind.Alert,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static Contract.StormLevel Convert(StormLevel level) => level switch
    {
        StormLevel.G1 => Contract.StormLevel.G1,
        StormLevel.G2 => Contract.StormLevel.G2,
        StormLevel.G3 => Contract.StormLevel.G3,
        StormLevel.G4 => Contract.StormLevel.G4,
        StormLevel.G5 => Contract.StormLevel.G5,
        _ => throw new ArgumentOutOfRangeException(nameof(level)),
    };
}
