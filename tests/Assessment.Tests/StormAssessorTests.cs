using Assessment.Core;
using Assessment.Core.Prediction;
using Assessment.Core.Rules;

namespace Assessment.Tests;

public class StormAssessorTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 2, 19, 0, 0, TimeSpan.Zero);
    private static readonly SpaceWeatherData NoData = new([], [], []);

    [Fact]
    public async Task Collects_the_findings_of_all_rules()
    {
        var data = new SpaceWeatherData(
            [new(Now.AddHours(-1), 4.67, KpStatus.Estimated), new(Now.AddHours(2), 6.67, KpStatus.Predicted)],
            [.. Enumerable.Range(1, 15).Select(minute => new SolarWindSample(Now.AddMinutes(-minute), -12, 600))],
            [new NoaaAlert("K06W", Now.AddHours(5))]);

        var assessment = await AssessAsync(new NoaaForecastPredictor(), data);

        Assert.Equal(Now, assessment.AssessedAt);
        Assert.Equal(
            [
                (WarningKind.Alert, StormLevel.G1),
                (WarningKind.Watch, StormLevel.G3),
                (WarningKind.Warning, StormLevel.G1),
                (WarningKind.Warning, StormLevel.G2),
            ],
            assessment.Findings.Select(finding => (finding.Kind, finding.Level)));

        // Only the alert is about now. The stronger watch is about the future.
        Assert.Equal(StormLevel.G1, assessment.CurrentLevel);
    }

    [Fact]
    public async Task Quiet_sun_gives_no_findings_and_no_level()
    {
        var assessment = await AssessAsync(new NoaaForecastPredictor(), NoData);

        Assert.Empty(assessment.Findings);
        Assert.Null(assessment.CurrentLevel);
    }

    // Shows that another model can be used without changing a rule.
    [Fact]
    public async Task Another_predictor_can_be_used()
    {
        var assessment = await AssessAsync(new AlwaysG5(), NoData);

        Assert.Equal(StormLevel.G5, Assert.Single(assessment.Findings).Level);
    }

    private static Task<StormAssessment> AssessAsync(IStormPredictor predictor, SpaceWeatherData data) =>
        new StormAssessor(
            predictor,
            [new ObservedKpRule(), new PredictedKpRule(), new SolarWindRule(new SolarWindLimits()), new NoaaWarningRule()])
        .AssessAsync(data, Now, TestContext.Current.CancellationToken);

    private sealed class AlwaysG5 : IStormPredictor
    {
        public Task<IReadOnlyList<KpPrediction>> PredictAsync(
            SpaceWeatherData data, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<KpPrediction>>([new KpPrediction(now.AddHours(1), 9)]);
    }
}
