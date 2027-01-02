using Assessment.Core;
using Assessment.Core.Rules;

namespace Assessment.Tests.Rules;

public class NoaaWarningRuleTests : RuleTest
{
    private readonly NoaaWarningRule _rule = new();

    [Theory]
    [InlineData("K04W", null)]
    [InlineData("K05W", StormLevel.G1)]
    [InlineData("K06W", StormLevel.G2)]
    [InlineData("K07W", StormLevel.G3)]
    [InlineData("K08W", StormLevel.G4)]
    [InlineData("K09W", StormLevel.G5)]
    [InlineData("K05A", null)] // An alert, not a warning.
    [InlineData("A20F", null)]
    public void Only_warnings_of_5_or_more_count(string productId, StormLevel? expected) =>
        Assert.Equal(expected, _rule.Evaluate(WithAlerts(new NoaaAlert(productId, At(21))))?.Level);

    [Fact]
    public void Warning_ends_when_noaa_says()
    {
        var finding = _rule.Evaluate(WithAlerts(new NoaaAlert("K05W", At(23, 59))));

        Assert.Equal(
            new StormFinding(
                WarningKind.Warning, StormLevel.G1, "NOAA warning K05W: K-index of 5 expected", At(23, 59)),
            finding);
    }

    [Fact]
    public void Cancelled_warning_has_no_end_and_does_not_count() =>
        Assert.Null(_rule.Evaluate(WithAlerts(new NoaaAlert("K05W", ValidUntil: null))));

    [Fact]
    public void Expired_warning_does_not_count() =>
        Assert.Null(_rule.Evaluate(WithAlerts(new NoaaAlert("K05W", Now))));

    [Fact]
    public void Strongest_warning_counts_and_the_longest_one_if_equal()
    {
        var finding = _rule.Evaluate(WithAlerts(
            new NoaaAlert("K06W", At(20)), new NoaaAlert("K06W", At(21)), new NoaaAlert("K05W", At(23))));

        Assert.Equal(StormLevel.G2, finding?.Level);
        Assert.Equal(At(21), finding?.ValidUntil);
    }
}
