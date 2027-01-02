namespace Assessment.Core;

/// <summary>The result of checking all rules once. It contains no drills.</summary>
public sealed record StormAssessment(Guid Id, DateTimeOffset AssessedAt, IReadOnlyList<StormFinding> Findings)
{
    /// <summary>The storm that is happening now, or null. Warnings and watches are about the future.</summary>
    public StormLevel? CurrentLevel =>
        Findings.Where(finding => finding.Kind == WarningKind.Alert).Max(finding => (StormLevel?)finding.Level);
}
