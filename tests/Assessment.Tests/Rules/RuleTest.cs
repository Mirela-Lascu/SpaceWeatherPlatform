using Assessment.Core;
using Assessment.Core.Prediction;
using Assessment.Core.Rules;

namespace Assessment.Tests.Rules;

/// <summary>Short ways to write the input of a rule. "Now" is 19:00, one hour into a Kp period.</summary>
public abstract class RuleTest
{
    protected static readonly DateTimeOffset Now = new(2027, 1, 2, 19, 0, 0, TimeSpan.Zero);

    /// <summary>A time on the same day. 24 and more are hours of the next day.</summary>
    protected static DateTimeOffset At(int hour, int minute = 0) => Now.Date.AddHours(hour).AddMinutes(minute).AsUtc();

    protected static RuleInput WithKp(params KpValue[] values) => new(Now, new(values, [], []), []);

    protected static RuleInput WithSolarWind(IEnumerable<SolarWindSample> samples) => new(Now, new([], [.. samples], []), []);

    protected static RuleInput WithAlerts(params NoaaAlert[] alerts) => new(Now, new([], [], alerts), []);

    protected static RuleInput WithPredictions(params KpPrediction[] predictions) => new(Now, new([], [], []), predictions);
}

internal static class DateTimeExtensions
{
    public static DateTimeOffset AsUtc(this DateTime time) => new(DateTime.SpecifyKind(time, DateTimeKind.Utc));
}
