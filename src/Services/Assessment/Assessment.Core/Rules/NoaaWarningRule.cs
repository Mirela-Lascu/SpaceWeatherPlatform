using System.Globalization;
using System.Text.RegularExpressions;

namespace Assessment.Core.Rules;

/// <summary>Warning from the official source: NOAA expects a K-index of 5 or more.</summary>
public sealed partial class NoaaWarningRule : IStormRule
{
    public StormFinding? Evaluate(RuleInput input)
    {
        var storms =
            from alert in input.Data.NoaaAlerts
            where alert.ValidUntil > input.Now // Also false for null: a cancelled warning has no end.
            let match = StormWarningCode().Match(alert.ProductId)
            where match.Success
            let kp = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
            orderby kp descending, alert.ValidUntil descending
            select new StormFinding(
                WarningKind.Warning,
                GeomagneticScale.LevelOf(kp)!.Value,
                $"NOAA warning {alert.ProductId}: K-index of {kp} expected",
                alert.ValidUntil!.Value);

        return storms.FirstOrDefault();
    }

    // K05W to K09W. K04W is below storm level, and K05A reports something that already happened.
    [GeneratedRegex("^K0([5-9])W$")]
    private static partial Regex StormWarningCode();
}
