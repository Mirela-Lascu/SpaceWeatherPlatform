using Assessment.Core;
using Assessment.Core.Rules;

namespace Assessment.Tests.Rules;

public class SolarWindRuleTests : RuleTest
{
    private readonly SolarWindRule _rule = new(new SolarWindLimits());

    [Theory]
    [InlineData(-10, 500, true)]
    [InlineData(-9.9, 500, false)]
    [InlineData(-10, 499, false)]
    [InlineData(10, 800, false)] // A northward field lets no energy in, however strong it is.
    public void Both_limits_must_be_reached(double bz, double speed, bool expected) =>
        Assert.Equal(expected, _rule.Evaluate(WithSolarWind(Minutes(15, bz, speed))) is not null);

    [Fact]
    public void Warning_is_valid_for_one_hour_after_the_newest_measurement()
    {
        var finding = _rule.Evaluate(WithSolarWind(Minutes(15, -12.5, 626.4)));

        Assert.Equal(
            new StormFinding(
                WarningKind.Warning, StormLevel.G1,
                "Solar wind: average Bz -12.5 nT and speed 626 km/s over 15 minutes", At(19, 57)),
            finding);
    }

    [Fact]
    public void Average_counts_and_not_a_single_minute()
    {
        var quietWithOnePeak = Minutes(14, 0, 600).Append(new SolarWindSample(Newest.AddMinutes(-14), -50, 600));
        var stormWithOneGap = Minutes(14, -12, 600).Append(new SolarWindSample(Newest.AddMinutes(-14), 2, 600));

        Assert.Null(_rule.Evaluate(WithSolarWind(quietWithOnePeak)));
        Assert.NotNull(_rule.Evaluate(WithSolarWind(stormWithOneGap)));
    }

    [Fact]
    public void Minutes_before_the_window_do_not_count()
    {
        var before = new SolarWindSample(Newest.AddMinutes(-15), 1000, 600);

        Assert.NotNull(_rule.Evaluate(WithSolarWind(Minutes(15, -10, 500).Append(before))));
    }

    [Fact]
    public void Too_few_measured_minutes_say_nothing()
    {
        Assert.NotNull(_rule.Evaluate(WithSolarWind(Minutes(10, -20, 800))));
        Assert.Null(_rule.Evaluate(WithSolarWind(Minutes(9, -20, 800))));
    }

    [Fact]
    public void Old_data_creates_no_warning()
    {
        var old = Minutes(15, -20, 800).Select(sample => sample with { Time = sample.Time.AddMinutes(-57) });

        Assert.Null(_rule.Evaluate(WithSolarWind(old)));
    }

    [Fact]
    public void No_data_is_no_finding() => Assert.Null(_rule.Evaluate(WithSolarWind([])));

    [Fact]
    public void Limits_can_be_changed()
    {
        var strict = new SolarWindRule(new SolarWindLimits { MaxBz = -15 });

        Assert.Null(strict.Evaluate(WithSolarWind(Minutes(15, -12, 600))));
    }

    // The data is always a few minutes old.
    private static DateTimeOffset Newest => At(18, 57);

    private static IEnumerable<SolarWindSample> Minutes(int count, double bz, double speed) =>
        Enumerable.Range(0, count).Select(minute => new SolarWindSample(Newest.AddMinutes(-minute), bz, speed));
}
