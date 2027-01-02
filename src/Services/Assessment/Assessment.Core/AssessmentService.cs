namespace Assessment.Core;

/// <summary>What happens when new data arrives: read it, check the rules, save the result, warn if needed.</summary>
public sealed class AssessmentService(
    IObservationClient observations, StormAssessor assessor, IAssessmentRepository repository, TimeProvider clock)
{
    /// <summary>Returns the warnings that were issued.</summary>
    public async Task<IReadOnlyList<StormWarning>> AssessAsync(CancellationToken cancellationToken)
    {
        var data = await observations.GetDataAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var assessment = await assessor.AssessAsync(data, now, cancellationToken);

        await repository.SaveAssessmentAsync(assessment, cancellationToken);
        return await repository.IssueWarningsAsync(
            earlier => WarningPolicy.Decide(assessment.Findings, earlier, isDrill: false, now), now, cancellationToken);
    }
}
