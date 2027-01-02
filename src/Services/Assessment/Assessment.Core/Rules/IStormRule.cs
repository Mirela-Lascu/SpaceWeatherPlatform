using System.Globalization;
using Assessment.Core.Prediction;

namespace Assessment.Core.Rules;

/// <summary>
/// One reason to warn people. A rule only calculates: it reads no clock, database or network, so it is
/// easy to test. A new reason is a new class, not a change to the existing ones (Strategy pattern).
/// </summary>
public interface IStormRule
{
    /// <summary>Returns null if there is nothing to warn about.</summary>
    StormFinding? Evaluate(RuleInput input);
}

/// <summary>Everything a rule can use.</summary>
public sealed record RuleInput(DateTimeOffset Now, SpaceWeatherData Data, IReadOnlyList<KpPrediction> Predictions);

/// <summary>Texts for people. They look the same on every computer, whatever its language settings.</summary>
internal static class ReasonText
{
    public static string Kp(double kp) => "Kp " + kp.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Period(DateTimeOffset start, DateTimeOffset end) => string.Create(
        CultureInfo.InvariantCulture, $"{start.UtcDateTime:d MMM HH:mm}-{end.UtcDateTime:HH:mm} UTC");
}
