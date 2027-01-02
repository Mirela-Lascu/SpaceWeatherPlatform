namespace Assessment.Core.Rules;

/// <summary>Watch, "storm likely": the prediction reaches storm level in the next 24 hours.</summary>
public sealed class PredictedKpRule : IStormRule
{
    private static readonly TimeSpan Horizon = TimeSpan.FromHours(24);

    public StormFinding? Evaluate(RuleInput input)
    {
        // The strongest period counts. If several are equal, the first one.
        var storms =
            from prediction in input.Predictions
            where prediction.End > input.Now && prediction.Start <= input.Now + Horizon
            let level = GeomagneticScale.LevelOf(prediction.Kp)
            where level is not null
            orderby prediction.Kp descending, prediction.Start
            select new StormFinding(
                WarningKind.Watch,
                level.Value,
                $"Predicted {ReasonText.Kp(prediction.Kp)} for {ReasonText.Period(prediction.Start, prediction.End)}",
                prediction.End);

        return storms.FirstOrDefault();
    }
}
