using Assessment.Core;
using Assessment.Core.Prediction;
using Assessment.Core.Rules;

namespace Assessment.Tests.Rules;

public class PredictedKpRuleTests : RuleTest
{
    private readonly PredictedKpRule _rule = new();

    [Theory]
    [InlineData(4.33, null)]
    [InlineData(4.67, StormLevel.G1)]
    [InlineData(5.67, StormLevel.G2)]
    public void Watch_starts_at_storm_level(double kp, StormLevel? expected) =>
        Assert.Equal(expected, _rule.Evaluate(WithPredictions(new KpPrediction(At(21), kp)))?.Level);

    [Fact]
    public void Watch_is_valid_until_the_predicted_period_ends()
    {
        var finding = _rule.Evaluate(WithPredictions(new KpPrediction(At(21), 5.67)));

        Assert.Equal(
            new StormFinding(WarningKind.Watch, StormLevel.G2, "Predicted Kp 5.67 for 2 Jan 21:00-00:00 UTC", At(24)),
            finding);
    }

    [Fact]
    public void Only_the_next_24_hours_count()
    {
        Assert.NotNull(_rule.Evaluate(WithPredictions(new KpPrediction(Now.AddHours(24), 9))));
        Assert.Null(_rule.Evaluate(WithPredictions(new KpPrediction(Now.AddHours(24).AddMinutes(1), 9))));
    }

    [Fact]
    public void Period_that_ended_does_not_count() =>
        Assert.Null(_rule.Evaluate(WithPredictions(new KpPrediction(At(16), 9)))); // Ends at 19:00, which is now.

    [Fact]
    public void Strongest_period_counts_and_the_first_one_if_equal()
    {
        var finding = _rule.Evaluate(WithPredictions(
            new KpPrediction(At(21), 5), new KpPrediction(At(30), 6), new KpPrediction(At(27), 6)));

        Assert.Equal(StormLevel.G2, finding?.Level);
        Assert.Equal(At(30), finding?.ValidUntil);
    }
}
