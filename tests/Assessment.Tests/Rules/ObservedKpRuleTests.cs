using Assessment.Core;
using Assessment.Core.Rules;

namespace Assessment.Tests.Rules;

public class ObservedKpRuleTests : RuleTest
{
    private readonly ObservedKpRule _rule = new();

    [Theory]
    [InlineData(4.33, null)]
    [InlineData(4.67, StormLevel.G1)]
    [InlineData(5.67, StormLevel.G2)]
    public void Alert_starts_at_storm_level(double kp, StormLevel? expected)
    {
        var finding = _rule.Evaluate(WithKp(new KpValue(At(18), kp, KpStatus.Estimated)));

        Assert.Equal(expected, finding?.Level);
    }

    [Fact]
    public void Estimate_is_valid_until_its_period_ends()
    {
        var finding = _rule.Evaluate(WithKp(new KpValue(At(18), 5.67, KpStatus.Estimated)));

        Assert.Equal(
            new StormFinding(WarningKind.Alert, StormLevel.G2, "Estimated Kp 5.67 for 2 Jan 18:00-21:00 UTC", At(21)),
            finding);
    }

    [Fact]
    public void Observed_value_is_valid_until_the_next_one_is_published()
    {
        var finding = _rule.Evaluate(WithKp(new KpValue(At(15), 5, KpStatus.Observed)));

        Assert.Equal(At(21), finding?.ValidUntil);
    }

    [Fact]
    public void Old_value_is_not_a_storm_now() =>
        Assert.Null(_rule.Evaluate(WithKp(
            new KpValue(At(12), 9, KpStatus.Observed), // Valid until 18:00.
            new KpValue(At(15), 9, KpStatus.Estimated))));

    [Fact]
    public void Estimate_for_a_period_that_has_not_started_is_not_a_storm_now() =>
        Assert.Null(_rule.Evaluate(WithKp(new KpValue(At(21), 9, KpStatus.Estimated))));

    [Fact]
    public void Predicted_value_is_not_a_storm_now() =>
        Assert.Null(_rule.Evaluate(WithKp(new KpValue(At(18), 9, KpStatus.Predicted))));

    [Fact]
    public void Strongest_value_counts()
    {
        var finding = _rule.Evaluate(WithKp(
            new KpValue(At(15), 6.67, KpStatus.Observed), new KpValue(At(18), 4.67, KpStatus.Estimated)));

        Assert.Equal(StormLevel.G3, finding?.Level);
    }

    [Fact]
    public void No_data_is_no_finding() => Assert.Null(_rule.Evaluate(WithKp()));
}
