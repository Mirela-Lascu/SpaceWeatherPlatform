namespace Assessment.Core;

public interface IAssessmentRepository
{
    Task SaveAssessmentAsync(StormAssessment assessment, CancellationToken cancellationToken);

    /// <summary>
    /// Shows the warnings that are still valid to the decision, and saves the new warnings it returns
    /// together with their events. Everything happens in one transaction, and only one caller at a time
    /// can do this. Otherwise two drills started together would not see each other, and both would be sent.
    /// </summary>
    Task<IReadOnlyList<StormWarning>> IssueWarningsAsync(
        Func<IReadOnlyList<StormWarning>, IReadOnlyList<StormWarning>> decide,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>Returns null if nothing was assessed yet.</summary>
    Task<StormAssessment?> GetNewestAssessmentAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<StormWarning>> GetWarningsAsync(DateTimeOffset since, CancellationToken cancellationToken);
}
