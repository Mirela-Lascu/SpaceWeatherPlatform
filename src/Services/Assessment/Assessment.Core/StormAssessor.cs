using Assessment.Core.Prediction;
using Assessment.Core.Rules;

namespace Assessment.Core;

/// <summary>Asks the predictor once, checks every rule and collects what they found.</summary>
public sealed class StormAssessor(IStormPredictor predictor, IEnumerable<IStormRule> rules)
{
    public async Task<StormAssessment> AssessAsync(
        SpaceWeatherData data, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var input = new RuleInput(now, data, await predictor.PredictAsync(data, now, cancellationToken));
        var findings = rules.Select(rule => rule.Evaluate(input)).OfType<StormFinding>().ToList();
        return new StormAssessment(Guid.CreateVersion7(now), now, findings);
    }
}
