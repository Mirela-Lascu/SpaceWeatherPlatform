using Assessment.Core;

namespace Assessment.Tests;

public class WarningPolicyTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 2, 19, 0, 0, TimeSpan.Zero);

    [Fact]
    public void First_finding_becomes_a_warning_with_the_same_content()
    {
        var finding = new StormFinding(WarningKind.Alert, StormLevel.G2, "Estimated Kp 5.67", Now.AddHours(2));

        var warning = Assert.Single(WarningPolicy.Decide([finding], [], isDrill: false, Now));

        Assert.NotEqual(Guid.Empty, warning.Id);
        Assert.Equal(
            new StormWarning(warning.Id, WarningKind.Alert, StormLevel.G2, "Estimated Kp 5.67", Now, Now.AddHours(2), false),
            warning);
    }

    // The heart of the policy: what was sent before, what is found now, and whether people are told.
    [Theory]
    [InlineData(WarningKind.Alert, StormLevel.G2, WarningKind.Alert, StormLevel.G2, false)] // the same again
    [InlineData(WarningKind.Alert, StormLevel.G2, WarningKind.Alert, StormLevel.G1, false)] // weaker
    [InlineData(WarningKind.Alert, StormLevel.G2, WarningKind.Alert, StormLevel.G3, true)] // stronger
    [InlineData(WarningKind.Watch, StormLevel.G1, WarningKind.Alert, StormLevel.G1, true)] // the expected storm starts
    [InlineData(WarningKind.Watch, StormLevel.G1, WarningKind.Warning, StormLevel.G1, true)] // it comes closer
    [InlineData(WarningKind.Watch, StormLevel.G3, WarningKind.Alert, StormLevel.G1, true)] // it starts, weaker than expected
    [InlineData(WarningKind.Alert, StormLevel.G1, WarningKind.Watch, StormLevel.G1, false)] // less urgent
    [InlineData(WarningKind.Alert, StormLevel.G1, WarningKind.Watch, StormLevel.G2, true)] // it will become stronger
    public void Only_a_stronger_or_more_urgent_finding_is_news(
        WarningKind sentKind, StormLevel sentLevel, WarningKind foundKind, StormLevel foundLevel, bool isNews)
    {
        var sent = Warning(sentKind, sentLevel, isDrill: false);

        var issued = WarningPolicy.Decide([Finding(foundKind, foundLevel)], [sent], isDrill: false, Now);

        Assert.Equal(isNews ? 1 : 0, issued.Count);
    }

    [Fact]
    public void Same_finding_is_sent_again_after_the_earlier_warning_expired()
    {
        var expired = Warning(WarningKind.Alert, StormLevel.G2, isDrill: false) with { ValidUntil = Now };

        Assert.Single(WarningPolicy.Decide([Finding(WarningKind.Alert, StormLevel.G2)], [expired], isDrill: false, Now));
    }

    [Fact]
    public void Active_g5_drill_does_not_block_a_real_g2_storm()
    {
        var drill = Warning(WarningKind.Alert, StormLevel.G5, isDrill: true);

        var issued = WarningPolicy.Decide([Finding(WarningKind.Alert, StormLevel.G2)], [drill], isDrill: false, Now);

        Assert.False(Assert.Single(issued).IsDrill);
    }

    [Fact]
    public void Real_warning_does_not_block_a_drill()
    {
        var real = Warning(WarningKind.Alert, StormLevel.G5, isDrill: false);

        var issued = WarningPolicy.Decide([Finding(WarningKind.Alert, StormLevel.G2)], [real], isDrill: true, Now);

        Assert.True(Assert.Single(issued).IsDrill);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Repeat_is_blocked_within_each_track_when_both_are_active(bool isDrill)
    {
        StormWarning[] earlier =
        [
            Warning(WarningKind.Alert, StormLevel.G2, isDrill: true),
            Warning(WarningKind.Alert, StormLevel.G2, isDrill: false),
        ];

        Assert.Empty(WarningPolicy.Decide([Finding(WarningKind.Alert, StormLevel.G2)], earlier, isDrill, Now));
    }

    [Fact]
    public void Findings_of_one_check_do_not_repeat_each_other()
    {
        // The order of the rules must not matter.
        var issued = WarningPolicy.Decide(
            [
                Finding(WarningKind.Watch, StormLevel.G2),
                Finding(WarningKind.Warning, StormLevel.G1),
                Finding(WarningKind.Warning, StormLevel.G2),
                Finding(WarningKind.Alert, StormLevel.G2),
                Finding(WarningKind.Watch, StormLevel.G4),
            ],
            [], isDrill: false, Now);

        Assert.Equal(
            [(WarningKind.Alert, StormLevel.G2), (WarningKind.Watch, StormLevel.G4)],
            issued.Select(warning => (warning.Kind, warning.Level)));
    }

    [Fact]
    public void Expired_finding_is_never_sent() =>
        Assert.Empty(WarningPolicy.Decide(
            [Finding(WarningKind.Alert, StormLevel.G5) with { ValidUntil = Now }], [], isDrill: false, Now));

    [Fact]
    public void Nothing_found_sends_nothing() => Assert.Empty(WarningPolicy.Decide([], [], isDrill: false, Now));

    private static StormFinding Finding(WarningKind kind, StormLevel level) => new(kind, level, "Test", Now.AddHours(2));

    private static StormWarning Warning(WarningKind kind, StormLevel level, bool isDrill) =>
        new(Guid.NewGuid(), kind, level, "Test", Now.AddHours(-1), Now.AddHours(1), isDrill);
}
